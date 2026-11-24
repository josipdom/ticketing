using Microsoft.EntityFrameworkCore;

namespace Ticketing.BuildingBlocks.Messaging;

public static class MessagingModelBuilderExtensions
{
    public static ModelBuilder AddOutboxAndInbox(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(outbox =>
        {
            outbox.ToTable("OutboxMessages");
            outbox.HasKey(m => m.Id);
            outbox.Property(m => m.Type).HasMaxLength(200);
            outbox.Property(m => m.Payload).HasColumnType("jsonb");
            outbox.Property(m => m.CorrelationId).HasMaxLength(64);
            outbox.HasIndex(m => m.OccurredAt).HasFilter("\"ProcessedAt\" IS NULL");
        });

        modelBuilder.Entity<InboxMessage>(inbox =>
        {
            inbox.ToTable("InboxMessages");
            inbox.HasKey(m => m.Id);
            inbox.Property(m => m.Type).HasMaxLength(200);
        });

        return modelBuilder;
    }
}
