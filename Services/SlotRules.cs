using Microsoft.EntityFrameworkCore;
using PickleHub.Data;
using PickleHub.Models;

namespace PickleHub.Services;

// Rules about time slots, all in Philippine time (UTC+8, no daylight saving).
public static class SlotRules
{
    public const int FirstStartHour = 7;   // first slot: 7:00 AM – 8:00 AM
    public const int LastStartHour = 20;   // last slot:  8:00 PM – 9:00 PM
    public const int MaxDaysAhead = 30;    // players can book up to 30 days ahead

    public static IEnumerable<int> StartHours =>
        Enumerable.Range(FirstStartHour, LastStartHour - FirstStartHour + 1);

    public static DateTime NowInManila() => DateTime.UtcNow.AddHours(8);

    public static DateOnly TodayInManila() => DateOnly.FromDateTime(NowInManila());

    public static bool IsValidStartHour(int hour) => hour >= FirstStartHour && hour <= LastStartHour;

    // A slot is "Past" once its start time has been reached.
    public static bool IsPast(DateOnly date, int startHour)
    {
        DateTime now = NowInManila();
        DateOnly today = DateOnly.FromDateTime(now);
        return date < today || (date == today && startHour <= now.Hour);
    }

    public static bool IsTooFarAhead(DateOnly date) => date > TodayInManila().AddDays(MaxDaysAhead);

    // 13 -> "1:00 PM"
    public static string FormatHour(int hour)
    {
        string suffix = hour >= 12 ? "PM" : "AM";
        int twelveHour = hour % 12 == 0 ? 12 : hour % 12;
        return $"{twelveHour}:00 {suffix}";
    }

    // 13 -> "1:00 PM – 2:00 PM"
    public static string FormatSlot(int startHour) => $"{FormatHour(startHour)} – {FormatHour(startHour + 1)}";

    // Builds the list of slots for one court and date, with each slot's status.
    public static async Task<List<SlotView>> GetSlotsAsync(PickleHubDbContext db, int courtId, DateOnly date)
    {
        List<int> reservedHours = await db.Reservations
            .Where(r => r.CourtId == courtId && r.Date == date && r.Status == ReservationStatus.Confirmed)
            .Select(r => r.StartHour)
            .ToListAsync();

        List<int> blockedHours = await db.BlockedSlots
            .Where(b => b.CourtId == courtId && b.Date == date)
            .Select(b => b.StartHour)
            .ToListAsync();

        var slots = new List<SlotView>();
        foreach (int hour in StartHours)
        {
            string status;
            if (IsPast(date, hour)) status = "Past";
            else if (reservedHours.Contains(hour)) status = "Reserved";
            else if (blockedHours.Contains(hour)) status = "Blocked";
            else status = "Available";

            slots.Add(new SlotView(hour, FormatSlot(hour), status));
        }
        return slots;
    }
}

public record SlotView(int StartHour, string Label, string Status);