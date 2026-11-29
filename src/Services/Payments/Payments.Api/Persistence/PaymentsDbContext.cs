using Microsoft.EntityFrameworkCore;
using Payments.Api.Domain;
using Ticketing.BuildingBlocks.Messaging;

namespace Payments.Api.Persistence;

public sealed class PaymentsDbContext(DbContextOptions<PaymentsDbContext> options) : DbContext(options)
{
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Payment>(payment =>
        {
            payment.HasKey(p => p.Id);
            payment.Property(p => p.Id).ValueGeneratedNever();
            payment.Property(p => p.UserId).HasMaxLength(100);
            payment.Property(p => p.Amount).HasPrecision(10, 2);
            payment.Property(p => p.Currency).HasMaxLength(3);
            payment.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
            payment.Property(p => p.ProviderReference).HasMaxLength(100);
            payment.Property(p => p.FailureReason).HasMaxLength(200);
            payment.Property(p => p.Version).IsRowVersion();

            // One payment per order, so a redelivered OrderPlaced can never create a second one.
            payment.HasIndex(p => p.OrderId).IsUnique();
        });

        modelBuilder.AddOutboxAndInbox();
    }
}
