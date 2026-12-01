namespace PickleHub.Models;

// A one-hour slot that an administrator has closed (for example, for maintenance).
public class BlockedSlot
{
    public int Id { get; set; }

    public int CourtId { get; set; }
    public Court? Court { get; set; }

    public DateOnly Date { get; set; }
    public int StartHour { get; set; }

    public int BlockedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}