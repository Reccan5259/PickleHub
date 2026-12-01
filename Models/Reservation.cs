using System.ComponentModel.DataAnnotations;

namespace PickleHub.Models;

// One player's booking of one court for one hour.
public class Reservation
{
    public int Id { get; set; }

    public int UserId { get; set; }
    public User? User { get; set; }

    public int CourtId { get; set; }
    public Court? Court { get; set; }

    // The day of play (Philippine date).
    public DateOnly Date { get; set; }

    // Start hour in 24-hour format, Philippine time. Example: 13 means 1:00 PM – 2:00 PM.
    public int StartHour { get; set; }

    [Required, MaxLength(20)]
    public string Status { get; set; } = ReservationStatus.Confirmed;

    // ----- Payment -----
    // Price in pesos, copied from the court's rate when the booking is made
    // (so later rate changes do not change old bookings).
    public int Amount { get; set; }

    [Required, MaxLength(20)]
    public string PaymentMethod { get; set; } = PaymentMethods.Cash;

    // GCash / Maya reference number typed by the player (empty for Cash).
    [MaxLength(20)]
    public string? PaymentReference { get; set; }

    [Required, MaxLength(20)]
    public string PaymentStatus { get; set; } = PaymentStatuses.Unpaid;

    public DateTime? PaidAtUtc { get; set; }

    // ----- Cancellation -----
    [MaxLength(200)]
    public string? CancellationReason { get; set; }

    // "Player" or "Admin": who cancelled the booking.
    [MaxLength(20)]
    public string? CancelledBy { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CancelledAtUtc { get; set; }

    // Booking code shown on screen, for example "PH-0007".
    public static string ToBookingCode(int id) => "PH-" + id.ToString("D4");
}

public static class ReservationStatus
{
    public const string Confirmed = "Confirmed";
    public const string Cancelled = "Cancelled";
}

public static class PaymentStatuses
{
    public const string Unpaid = "Unpaid";
    public const string Paid = "Paid";
}

public static class PaymentMethods
{
    public const string Cash = "Cash";
    public const string GCash = "GCash";
    public const string Maya = "Maya";

    public static readonly string[] All = { Cash, GCash, Maya };

    // GCash and Maya payments need a reference number from the player's app.
    public static bool NeedsReference(string method) => method == GCash || method == Maya;
}