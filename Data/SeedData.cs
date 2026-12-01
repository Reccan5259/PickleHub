using PickleHub.Models;
using PickleHub.Services;

namespace PickleHub.Data;

// Creates the database file (if needed) and adds starting data the first time the app runs.
public static class SeedData
{
    public static void Initialize(PickleHubDbContext db)
    {
        // Creates picklehub.db and all tables if they do not exist yet.
        db.Database.EnsureCreated();

        if (!db.Courts.Any())
        {
            db.Courts.Add(new Court { Name = "Court 1", HourlyRate = 300 });
            db.Courts.Add(new Court { Name = "Court 2", HourlyRate = 300 });
            db.Courts.Add(new Court { Name = "Court 3", HourlyRate = 400 });
            db.SaveChanges();
        }

        if (db.Users.Any())
        {
            return; // Sample accounts were already added on an earlier run.
        }

        // Sample accounts for testing. Change these passwords before any real use.
        var admin = NewUser("PickleHub Administrator", "admin@example.test", "09170000000", Roles.Admin);
        var player = NewUser("Sample Player", "player@example.test", "09171234567", Roles.Player);
        var juan = NewUser("Juan Dela Cruz", "juan@example.test", "09181234567", Roles.Player);
        var maria = NewUser("Maria Santos", "maria@example.test", "09191234567", Roles.Player);
        db.Users.Add(admin);
        db.Users.Add(player);
        db.Users.Add(juan);
        db.Users.Add(maria);
        db.SaveChanges();

        var courts = db.Courts.OrderBy(c => c.Id).ToList();
        var today = SlotRules.TodayInManila();

        // A few sample reservations in the coming days, so the dashboards are not empty.
        db.Reservations.Add(new Reservation
        {
            UserId = player.Id, CourtId = courts[0].Id, Date = today.AddDays(1), StartHour = 9,
            Amount = courts[0].HourlyRate, PaymentMethod = PaymentMethods.GCash, PaymentReference = "1012345678901",
            PaymentStatus = PaymentStatuses.Paid, PaidAtUtc = DateTime.UtcNow
        });
        db.Reservations.Add(new Reservation
        {
            UserId = juan.Id, CourtId = courts[1].Id, Date = today.AddDays(1), StartHour = 17,
            Amount = courts[1].HourlyRate, PaymentMethod = PaymentMethods.Cash
        });
        db.Reservations.Add(new Reservation
        {
            UserId = maria.Id, CourtId = courts[2].Id, Date = today.AddDays(2), StartHour = 10,
            Amount = courts[2].HourlyRate, PaymentMethod = PaymentMethods.Maya, PaymentReference = "MY2026120001"
        });
        db.Reservations.Add(new Reservation
        {
            UserId = juan.Id, CourtId = courts[0].Id, Date = today.AddDays(2), StartHour = 18,
            Amount = courts[0].HourlyRate, PaymentMethod = PaymentMethods.Cash,
            Status = ReservationStatus.Cancelled, CancellationReason = "Schedule conflict at work.",
            CancelledBy = Roles.Player, CancelledAtUtc = DateTime.UtcNow
        });

        // One sample blocked slot (for example, court maintenance).
        db.BlockedSlots.Add(new BlockedSlot { CourtId = courts[1].Id, Date = today.AddDays(1), StartHour = 14, BlockedByUserId = admin.Id });

        db.SaveChanges();
    }

    private static User NewUser(string fullName, string email, string contactNumber, string role)
    {
        return new User
        {
            FullName = fullName,
            Email = email,
            ContactNumber = contactNumber,
            PasswordHash = PasswordHashing.Hash("Pickle123"),
            Role = role
        };
    }
}