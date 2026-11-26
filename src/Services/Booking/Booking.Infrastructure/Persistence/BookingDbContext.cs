using Booking.Domain;
using Microsoft.EntityFrameworkCore;
using Ticketing.BuildingBlocks.Messaging;

namespace Booking.Infrastructure.Persistence;

public sealed class BookingDbContext(DbContextOptions<BookingDbContext> options) : DbContext(options)
{
    public const string OneActiveHoldIndex = "IX_Holds_EventId_UserId_Active";

    public DbSet<BookableEvent> Events => Set<BookableEvent>();
    public DbSet<EventSeat> Seats => Set<EventSeat>();
    public DbSet<Hold> Holds => Set<Hold>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BookableEvent>(@event =>
        {
            @event.HasKey(e => e.Id);
            @event.Property(e => e.Id).ValueGeneratedNever();
            @event.Property(e => e.Name).HasMaxLength(200);
        });

        modelBuilder.Entity<EventSeat>(seat =>
        {
            seat.HasKey(s => new { s.EventId, s.SeatId });
            seat.Property(s => s.SeatId).HasMaxLength(20);
            seat.Property(s => s.SectionCode).HasMaxLength(3);
            seat.Property(s => s.Price).HasPrecision(10, 2);
            seat.Property(s => s.Status).HasConversion<string>().HasMaxLength(20);
            seat.HasIndex(s => s.HoldId);
            seat.HasOne<BookableEvent>().WithMany().HasForeignKey(s => s.EventId);
        });

        modelBuilder.Entity<Hold>(hold =>
        {
            hold.HasKey(h => h.Id);
            hold.Property(h => h.Id).ValueGeneratedNever();
            hold.Property(h => h.UserId).HasMaxLength(100);
            hold.Property(h => h.Status).HasConversion<string>().HasMaxLength(20);
            hold.Property(h => h.SeatIds).HasField("_seatIds");
            hold.Property(h => h.Version).IsRowVersion();
            hold.HasOne<BookableEvent>().WithMany().HasForeignKey(h => h.EventId);

            // The database, not application code, guarantees one active hold per user and event.
            hold.HasIndex(h => new { h.EventId, h.UserId })
                .HasDatabaseName(OneActiveHoldIndex)
                .IsUnique()
                .HasFilter("\"Status\" = 'Active'");
            hold.HasIndex(h => h.ExpiresAt).HasFilter("\"Status\" = 'Active'");
        });

        modelBuilder.AddOutboxAndInbox();
    }
}
