using Microsoft.EntityFrameworkCore;
using Ticketing.BuildingBlocks.Messaging;
using Tickets.Api.Domain;

namespace Tickets.Api.Persistence;

public sealed class TicketsDbContext(DbContextOptions<TicketsDbContext> options) : DbContext(options)
{
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Ticket>(ticket =>
        {
            ticket.HasKey(t => t.Id);
            ticket.Property(t => t.Id).ValueGeneratedNever();
            ticket.Property(t => t.UserId).HasMaxLength(100);
            ticket.Property(t => t.EventName).HasMaxLength(200);
            ticket.Property(t => t.SeatId).HasMaxLength(20);
            ticket.Property(t => t.SectionCode).HasMaxLength(3);
            ticket.Property(t => t.Price).HasPrecision(10, 2);
            ticket.HasIndex(t => t.UserId);

            // One ticket per seat of an order, even if OrderConfirmed is handled twice.
            ticket.HasIndex(t => new { t.OrderId, t.SeatId }).IsUnique();
        });

        modelBuilder.AddOutboxAndInbox();
    }
}
