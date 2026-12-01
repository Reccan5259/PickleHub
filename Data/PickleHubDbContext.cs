using Microsoft.EntityFrameworkCore;
using PickleHub.Models;

namespace PickleHub.Data;

// The bridge between the C# classes in Models/ and the tables in picklehub.db.
public class PickleHubDbContext : DbContext
{
    public PickleHubDbContext(DbContextOptions<PickleHubDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Court> Courts => Set<Court>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<BlockedSlot> BlockedSlots => Set<BlockedSlot>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // No two accounts can use the same email.
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();

        // Double-booking protection inside the database itself:
        // only ONE confirmed reservation per court, date and hour.
        // (Cancelled reservations are ignored, so a cancelled slot can be booked again.)
        modelBuilder.Entity<Reservation>()
            .HasIndex(r => new { r.CourtId, r.Date, r.StartHour })
            .IsUnique()
            .HasFilter("\"Status\" = 'Confirmed'");

        // A slot can only be blocked once.
        modelBuilder.Entity<BlockedSlot>()
            .HasIndex(b => new { b.CourtId, b.Date, b.StartHour })
            .IsUnique();
    }
}