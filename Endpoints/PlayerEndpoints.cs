using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PickleHub.Data;
using PickleHub.Models;
using PickleHub.Services;

namespace PickleHub.Endpoints;

// Courts, the court schedule, and a player's own reservations.
public static class PlayerEndpoints
{
    public static void MapPlayerEndpoints(this WebApplication app)
    {
        // Any logged-in user (player or admin) can see courts and slots.
        app.MapGet("/api/courts", GetCourtsAsync).RequireAuthorization();
        app.MapGet("/api/slots", GetSlotsAsync).RequireAuthorization();

        // Only players can book and manage their own reservations.
        var group = app.MapGroup("/api/reservations").RequireAuthorization("PlayerOnly");
        group.MapPost("", CreateReservationAsync);
        group.MapGet("/mine", GetMyReservationsAsync);
        group.MapPost("/{id:int}/cancel", CancelMyReservationAsync);
    }

    // GET /api/courts
    private static async Task<IResult> GetCourtsAsync(PickleHubDbContext db)
    {
        var courts = await db.Courts
            .OrderBy(c => c.Id)
            .Select(c => new { id = c.Id, name = c.Name, hourlyRate = c.HourlyRate })
            .ToListAsync();
        return Results.Ok(courts);
    }

    // GET /api/slots?courtId=1&date=2026-12-01
    private static async Task<IResult> GetSlotsAsync(int courtId, DateOnly date, PickleHubDbContext db)
    {
        Court? court = await db.Courts.FindAsync(courtId);
        if (court == null)
        {
            return Results.NotFound(new { message = "Court not found." });
        }

        List<SlotView> slots = await SlotRules.GetSlotsAsync(db, courtId, date);
        return Results.Ok(new { courtId, courtName = court.Name, hourlyRate = court.HourlyRate, date, slots });
    }

    // POST /api/reservations
    // body: { "courtId": 1, "date": "2026-12-01", "startHour": 15, "paymentMethod": "GCash", "paymentReference": "1012345678901" }
    private static async Task<IResult> CreateReservationAsync(CreateReservationRequest request, ClaimsPrincipal user, PickleHubDbContext db)
    {
        Court? court = await db.Courts.FindAsync(request.CourtId);
        if (court == null)
        {
            return Results.BadRequest(new { message = "Please choose a valid court." });
        }
        if (!SlotRules.IsValidStartHour(request.StartHour))
        {
            return Results.BadRequest(new { message = "Please choose a valid time slot." });
        }
        if (SlotRules.IsPast(request.Date, request.StartHour))
        {
            return Results.BadRequest(new { message = "This time slot has already started or passed." });
        }
        if (SlotRules.IsTooFarAhead(request.Date))
        {
            return Results.BadRequest(new { message = $"You can only book up to {SlotRules.MaxDaysAhead} days ahead." });
        }

        // ----- Payment details -----
        string paymentMethod = (request.PaymentMethod ?? "").Trim();
        if (!PaymentMethods.All.Contains(paymentMethod))
        {
            return Results.BadRequest(new { message = "Please choose a payment method: Cash, GCash, or Maya." });
        }

        string? paymentReference = null;
        if (PaymentMethods.NeedsReference(paymentMethod))
        {
            paymentReference = (request.PaymentReference ?? "").Trim();
            if (!InputRules.IsValidReference(paymentReference))
            {
                return Results.BadRequest(new { message = $"Please enter the {paymentMethod} reference number (6–20 letters or numbers)." });
            }
        }

        // ----- Slot availability -----
        bool isBlocked = await db.BlockedSlots.AnyAsync(b =>
            b.CourtId == request.CourtId && b.Date == request.Date && b.StartHour == request.StartHour);
        if (isBlocked)
        {
            return Results.Conflict(new { message = "This slot is blocked by the administrator." });
        }

        bool isTaken = await db.Reservations.AnyAsync(r =>
            r.CourtId == request.CourtId && r.Date == request.Date &&
            r.StartHour == request.StartHour && r.Status == ReservationStatus.Confirmed);
        if (isTaken)
        {
            return Results.Conflict(new { message = "Sorry, this slot has already been reserved." });
        }

        var reservation = new Reservation
        {
            UserId = user.GetUserId(),
            CourtId = request.CourtId,
            Date = request.Date,
            StartHour = request.StartHour,
            Status = ReservationStatus.Confirmed,
            Amount = court.HourlyRate,
            PaymentMethod = paymentMethod,
            PaymentReference = paymentReference,
            PaymentStatus = PaymentStatuses.Unpaid      // the admin marks it Paid after checking
        };
        db.Reservations.Add(reservation);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // The unique index caught two people booking the same slot at the same moment.
            return Results.Conflict(new { message = "Sorry, this slot was just reserved by someone else." });
        }

        return Results.Ok(new
        {
            id = reservation.Id,
            bookingCode = Reservation.ToBookingCode(reservation.Id),
            courtName = court.Name,
            date = reservation.Date,
            timeLabel = SlotRules.FormatSlot(reservation.StartHour),
            amount = reservation.Amount,
            paymentMethod = reservation.PaymentMethod,
            message = "Reservation confirmed."
        });
    }

    // GET /api/reservations/mine
    private static async Task<IResult> GetMyReservationsAsync(ClaimsPrincipal user, PickleHubDbContext db)
    {
        int userId = user.GetUserId();

        var rows = await (
            from r in db.Reservations
            join c in db.Courts on r.CourtId equals c.Id
            where r.UserId == userId
            orderby r.Date descending, r.StartHour descending
            select new
            {
                r.Id, CourtName = c.Name, r.Date, r.StartHour, r.Status,
                r.Amount, r.PaymentMethod, r.PaymentReference, r.PaymentStatus,
                r.CancellationReason, r.CancelledBy
            }
        ).ToListAsync();

        // Formatting is done here in C# (after loading from the database).
        var result = rows.Select(r => new
        {
            id = r.Id,
            bookingCode = Reservation.ToBookingCode(r.Id),
            courtName = r.CourtName,
            date = r.Date,
            timeLabel = SlotRules.FormatSlot(r.StartHour),
            status = r.Status,
            amount = r.Amount,
            paymentMethod = r.PaymentMethod,
            paymentReference = r.PaymentReference,
            paymentStatus = r.PaymentStatus,
            cancellationReason = r.CancellationReason,
            cancelledBy = r.CancelledBy,
            canCancel = r.Status == ReservationStatus.Confirmed && !SlotRules.IsPast(r.Date, r.StartHour)
        });

        return Results.Ok(result);
    }

    // POST /api/reservations/5/cancel   body: { "reason": "..." }
    private static async Task<IResult> CancelMyReservationAsync(int id, CancelRequest request, ClaimsPrincipal user, PickleHubDbContext db)
    {
        Reservation? reservation = await db.Reservations.FindAsync(id);

        // Players can only cancel their OWN reservations.
        if (reservation == null || reservation.UserId != user.GetUserId())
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
        reservation.CancelledBy = Roles.Player;
        reservation.CancelledAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();

        string message = $"Reservation {Reservation.ToBookingCode(id)} has been cancelled.";
        if (reservation.PaymentStatus == PaymentStatuses.Paid)
        {
            message += " Since it was already paid, please contact the front desk about your refund.";
        }
        return Results.Ok(new { message });
    }
}