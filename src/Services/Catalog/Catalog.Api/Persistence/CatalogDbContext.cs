using Catalog.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Ticketing.BuildingBlocks.Messaging;

namespace Catalog.Api.Persistence;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public DbSet<Venue> Venues => Set<Venue>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Venue>(venue =>
        {
            venue.HasKey(v => v.Id);
            venue.Property(v => v.Name).HasMaxLength(200);
            venue.Property(v => v.City).HasMaxLength(100);

            // Sections are always read and written with their venue, so a JSON column is enough.
            venue.OwnsMany(v => v.Sections, section => section.ToJson());
        });

        modelBuilder.Entity<Event>(@event =>
        {
            @event.HasKey(e => e.Id);
            @event.Property(e => e.Name).HasMaxLength(200);
            @event.Property(e => e.Description).HasMaxLength(2000);
            @event.Property(e => e.Status).HasConversion<string>().HasMaxLength(20);
            @event.HasIndex(e => new { e.Status, e.StartsAt });
            @event.HasOne<Venue>().WithMany().HasForeignKey(e => e.VenueId);
            @event.OwnsMany(e => e.Prices, price => price.ToJson());
        });

        modelBuilder.AddOutboxAndInbox();
    }
}
