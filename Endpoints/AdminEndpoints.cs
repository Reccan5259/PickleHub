using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PickleHub.Data;
using PickleHub.Models;
using PickleHub.Services;

namespace PickleHub.Endpoints;

// Administrator-only features: reservations, payments, slots, court rates, and reports.
public static class AdminEndpoints
{
    public static void MapAdminEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/admin").RequireAuthorization("AdminOnly");

        group.MapGet("/reservations", GetReservationsAsync);
        group.MapPost("/reservations/{id:int}/cancel", CancelReservationAsync);
        group.MapPost("/reservations/{id:int}/payment", SetPaymentStatusAsync);

        group.MapGet("/slots", GetSlotsAsync);
        group.MapPost("/slots/block", BlockSlotAsync);
        group.MapPost("/slots/unblock", UnblockSlotAsync);

        group.MapPost("/courts/{id:int}/rate", SetCourtRateAsync);

        group.MapGet("/report", GetReportAsync);
    }

    // GET /api/admin/reservations?courtId=1&date=2026-12-01&paymentStatus=Unpaid   (all filters optional)
    private static async Task<IResult> GetReservationsAsync(int? courtId, DateOnly? date, string? paymentStatus, PickleHubDbContext db)
    {
        var query =
            from r in db.Reservations
            join u in db.Users on r.UserId equals u.Id
            join c in db.Courts on r.CourtId equals c.Id
            select new
            {
                r.Id, PlayerName = u.FullName, PlayerEmail = u.Email, PlayerContact = u.ContactNumber,
                r.CourtId, CourtName = c.Name, r.Date, r.StartHour, r.Status,
                r.Amount, r.PaymentMethod, r.PaymentReference, r.PaymentStatus,
                r.CancellationReason, r.CancelledBy
            };

        if (courtId.HasValue)
        {
            query = query.Where(x => x.CourtId == courtId.Value);
        }
        if (date.HasValue)
        {
            query = query.Where(x => x.Date == date.Value);
        }
        if (paymentStatus == PaymentStatuses.Paid || paymentStatus == PaymentStatuses.Unpaid)
        {
            query = query.Where(x => x.PaymentStatus == paymentStatus && x.Status == ReservationStatus.Confirmed);
        }

        var rows = await query
            .OrderBy(x => x.Date)
            .ThenBy(x => x.StartHour)
            .ThenBy(x => x.CourtId)
            .ToListAsync();

        var result = rows.Select(x => new
        {
            id = x.Id,
            bookingCode = Reservation.ToBookingCode(x.Id),
            playerName = x.PlayerName,
            playerEmail = x.PlayerEmail,
            playerContact = x.PlayerContact,
            courtName = x.CourtName,
            date = x.Date,
            timeLabel = SlotRules.FormatSlot(x.StartHour),
            status = x.Status,
            amount = x.Amount,
            paymentMethod = x.PaymentMethod,
            paymentReference = x.PaymentReference,
            paymentStatus = x.PaymentStatus,
            cancellationReason = x.CancellationReason,
            cancelledBy = x.CancelledBy,
            canCancel = x.Status == ReservationStatus.Confirmed && !SlotRules.IsPast(x.Date, x.StartHour),
            canChangePayment = x.Status == ReservationStatus.Confirmed
        });

        return Results.Ok(result);
    }

    // POST /api/admin/reservations/5/cancel   body: { "reason": "..." }
    private static async Task<IResult> CancelReservationAsync(int id, CancelRequest request, PickleHubDbContext db)
    {
        Reservation? reservation = await db.Reservations.FindAsync(id);
        if (reservation == null)
        {
            return Results.NotFound(new { message = "Reservation not found." });
        }
        if (reservation.Status != ReservationStatus.Confirmed)
        {
            return Results.BadRequest(new { message = "This reservation is already cancelled." });
        }
        if (SlotRules.IsPast(reservation.Date, reservation.StartHour))
        {
            return Results.BadRequest(new { message = "Past reservations cannot be cancelled." });
        }

        string reason = (request.Reason ?? "").Trim();
        string? reasonError = InputRules.CheckReason(reason);
        if (reasonError != null)
        {
            return Results.BadRequest(new { message = reasonError });
        }

        reservation.Status = ReservationStatus.Cancelled;
        reservation.CancellationReason = reason;
        reservation.CancelledBy = Roles.Admin;
        reservation.CancelledAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();

        string message = $"Reservation {Reservation.ToBookingCode(id)} has been cancelled.";
        if (reservation.PaymentStatus == PaymentStatuses.Paid)
        {
            message += " It was already paid, so remember to refund the player.";
        }
        return Results.Ok(new { message });
    }

    // POST /api/admin/reservations/5/payment   body: { "status": "Paid" }  or  { "status": "Unpaid" }
    private static async Task<IResult> SetPaymentStatusAsync(int id, PaymentStatusRequest request, PickleHubDbContext db)
    {
        Reservation? reservation = await db.Reservations.FindAsync(id);
        if (reservation == null)
        {
            return Results.NotFound(new { message = "Reservation not found." });
        }
        if (reservation.Status != ReservationStatus.Confirmed)
        {
            return Results.BadRequest(new { message = "Payment can only be updated for confirmed reservations." });
        }
        if (request.Status != PaymentStatuses.Paid && request.Status != PaymentStatuses.Unpaid)
        {
            return Results.BadRequest(new { message = "Payment status must be Paid or Unpaid." });
        }

        reservation.PaymentStatus = request.Status;
        reservation.PaidAtUtc = request.Status == PaymentStatuses.Paid ? DateTime.UtcNow : null;
        await db.SaveChangesAsync();

        return Results.Ok(new { message = $"{Reservation.ToBookingCode(id)} is now marked as {request.Status}." });
    }

    // GET /api/admin/slots?courtId=1&date=2026-12-01
    private static async Task<IResult> GetSlotsAsync(int courtId, DateOnly date, PickleHubDbContext db)
    {
        Court? court = await db.Courts.FindAsync(courtId);
        if (court == null)
        {
            return Results.NotFound(new { message = "Court not found." });
        }

        List<SlotView> slots = await SlotRules.GetSlotsAsync(db, courtId, date);
        return Results.Ok(new { courtId, courtName = court.Name, date, slots });
    }

    // POST /api/admin/slots/block   body: { "courtId": 1, "date": "2026-12-01", "startHour": 15 }
    private static async Task<IResult> BlockSlotAsync(SlotRequest request, ClaimsPrincipal user, PickleHubDbContext db)
    {
        Court? court = await db.Courts.FindAsync(request.CourtId);
        if (court == null || !SlotRules.IsValidStartHour(request.StartHour))
        {
            return Results.BadRequest(new { message = "Please choose a valid court and time slot." });
        }
        if (SlotRules.IsPast(request.Date, request.StartHour))
        {
            return Results.BadRequest(new { message = "Past slots cannot be blocked." });
        }

        bool isReserved = await db.Reservations.AnyAsync(r =>
            r.CourtId == request.CourtId && r.Date == request.Date &&
            r.StartHour == request.StartHour && r.Status == ReservationStatus.Confirmed);
        if (isReserved)
        {
            return Results.Conflict(new { message = "This slot has a reservation. Cancel the reservation first, then block the slot." });
        }

        bool alreadyBlocked = await db.BlockedSlots.AnyAsync(b =>
            b.CourtId == request.CourtId && b.Date == request.Date && b.StartHour == request.StartHour);
        if (alreadyBlocked)
        {
            return Results.Conflict(new { message = "This slot is already blocked." });
        }

        db.BlockedSlots.Add(new BlockedSlot
        {
            CourtId = request.CourtId,
            Date = request.Date,
            StartHour = request.StartHour,
            BlockedByUserId = user.GetUserId()
        });

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Results.Conflict(new { message = "This slot is already blocked." });
        }

        return Results.Ok(new { message = $"{court.Name}, {SlotRules.FormatSlot(request.StartHour)} is now blocked." });
    }

    // POST /api/admin/slots/unblock   body: { "courtId": 1, "date": "2026-12-01", "startHour": 15 }
    private static async Task<IResult> UnblockSlotAsync(SlotRequest request, PickleHubDbContext db)
    {
        BlockedSlot? blocked = await db.BlockedSlots.FirstOrDefaultAsync(b =>
            b.CourtId == request.CourtId && b.Date == request.Date && b.StartHour == request.StartHour);
        if (blocked == null)
        {
            return Results.NotFound(new { message = "This slot is not blocked." });
        }
        if (SlotRules.IsPast(request.Date, request.StartHour))
        {
            return Results.BadRequest(new { message = "Past slots cannot be changed." });
        }

        db.BlockedSlots.Remove(blocked);
        await db.SaveChangesAsync();

        return Results.Ok(new { message = $"{SlotRules.FormatSlot(request.StartHour)} is now available." });
    }

    // POST /api/admin/courts/1/rate   body: { "hourlyRate": 350 }
    private static async Task<IResult> SetCourtRateAsync(int id, CourtRateRequest request, PickleHubDbContext db)
    {
        Court? court = await db.Courts.FindAsync(id);
        if (court == null)
        {
            return Results.NotFound(new { message = "Court not found." });
        }
        if (request.HourlyRate < 0 || request.HourlyRate > 100_000)
        {
            return Results.BadRequest(new { message = "Please enter a rate from ₱0 to ₱100,000." });
        }

        court.HourlyRate = request.HourlyRate;
        await db.SaveChangesAsync();

        return Results.Ok(new { message = $"{court.Name} rate is now ₱{court.HourlyRate:N0} per hour. Existing bookings keep their original price." });
    }

    // GET /api/admin/report?from=2026-12-01&to=2026-12-31
    private static async Task<IResult> GetReportAsync(DateOnly from, DateOnly to, PickleHubDbContext db)
    {
        if (to < from)
        {
            return Results.BadRequest(new { message = "The 'To' date must be on or after the 'From' date." });
        }
        if (to.DayNumber - from.DayNumber > 366)
        {
            return Results.BadRequest(new { message = "Please choose a date range of one year or less." });
        }

        // "from" is a keyword inside LINQ queries, so copy the dates into other names first.
        DateOnly startDate = from;
        DateOnly endDate = to;

        var rows = await (
            from r in db.Reservations
            join c in db.Courts on r.CourtId equals c.Id
            where r.Date >= startDate && r.Date <= endDate
            select new { r.CourtId, CourtName = c.Name, r.StartHour, r.Status, r.Amount, r.PaymentMethod, r.PaymentStatus }
        ).ToListAsync();

        var courts = await db.Courts.OrderBy(c => c.Id).ToListAsync();

        // Totals are added up here in C# (SQLite cannot add up money columns reliably).
        var confirmed = rows.Where(r => r.Status == ReservationStatus.Confirmed).ToList();

        var summary = new
        {
            confirmedBookings = confirmed.Count,
            cancelledBookings = rows.Count(r => r.Status == ReservationStatus.Cancelled),
            amountCollected = confirmed.Where(r => r.PaymentStatus == PaymentStatuses.Paid).Sum(r => r.Amount),
            amountUnpaid = confirmed.Where(r => r.PaymentStatus == PaymentStatuses.Unpaid).Sum(r => r.Amount)
        };

        var byCourt = courts.Select(c => new
        {
            courtName = c.Name,
            hourlyRate = c.HourlyRate,
            confirmedBookings = confirmed.Count(r => r.CourtId == c.Id),
            cancelledBookings = rows.Count(r => r.CourtId == c.Id && r.Status == ReservationStatus.Cancelled),
            amountCollected = confirmed.Where(r => r.CourtId == c.Id && r.PaymentStatus == PaymentStatuses.Paid).Sum(r => r.Amount),
            amountUnpaid = confirmed.Where(r => r.CourtId == c.Id && r.PaymentStatus == PaymentStatuses.Unpaid).Sum(r => r.Amount)
        });

        var byPaymentMethod = PaymentMethods.All.Select(m => new
        {
            paymentMethod = m,
            bookings = confirmed.Count(r => r.PaymentMethod == m),
            amountCollected = confirmed.Where(r => r.PaymentMethod == m && r.PaymentStatus == PaymentStatuses.Paid).Sum(r => r.Amount)
        });

        var busiestHours = confirmed
            .GroupBy(r => r.StartHour)
            .Select(g => new { startHour = g.Key, timeLabel = SlotRules.FormatSlot(g.Key), bookings = g.Count() })
            .OrderByDescending(x => x.bookings)
            .ThenBy(x => x.startHour)
            .Take(3);

        return Results.Ok(new { from, to, summary, byCourt, byPaymentMethod, busiestHours });
    }
}