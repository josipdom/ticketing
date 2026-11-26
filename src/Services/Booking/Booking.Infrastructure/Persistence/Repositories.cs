using Booking.Application.Abstractions;
using Booking.Domain;
using Microsoft.EntityFrameworkCore;

namespace Booking.Infrastructure.Persistence;

internal sealed class EventRepository(BookingDbContext dbContext) : IEventRepository
{
    public Task<BookableEvent?> GetAsync(Guid eventId, CancellationToken cancellationToken) =>
        dbContext.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == eventId, cancellationToken);
}

internal sealed class HoldRepository(BookingDbContext dbContext) : IHoldRepository
{
    public Task<Hold?> GetAsync(Guid holdId, CancellationToken cancellationToken) =>
        dbContext.Holds.FirstOrDefaultAsync(h => h.Id == holdId, cancellationToken);

    public Task<Hold?> GetActiveAsync(Guid eventId, string userId, CancellationToken cancellationToken) =>
        dbContext.Holds.FirstOrDefaultAsync(
            h => h.EventId == eventId && h.UserId == userId && h.Status == HoldStatus.Active, cancellationToken);

    public void Add(Hold hold) => dbContext.Holds.Add(hold);

    public async Task<IReadOnlyList<Hold>> LockExpiredAsync(DateTimeOffset now, int batchSize, CancellationToken cancellationToken) =>
        await dbContext.Holds
            .FromSql($"""
                SELECT *, xmin FROM "Holds"
                WHERE "Status" = 'Active' AND "ExpiresAt" <= {now}
                ORDER BY "ExpiresAt"
                LIMIT {batchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);
}

internal sealed class SeatInventory(BookingDbContext dbContext) : ISeatInventory
{
    public async Task<IReadOnlyList<EventSeat>> GetSeatsAsync(Guid eventId, CancellationToken cancellationToken) =>
        await dbContext.Seats.AsNoTracking()
            .Where(s => s.EventId == eventId)
            .ToListAsync(cancellationToken);

    // One UPDATE with the status in the WHERE clause. Under concurrent requests PostgreSQL locks
    // each row and re-checks the condition, so a seat can be claimed by exactly one hold.
    public Task<int> ClaimAsync(Guid eventId, IReadOnlyList<string> seatIds, Guid holdId, CancellationToken cancellationToken) =>
        dbContext.Seats
            .Where(s => s.EventId == eventId && seatIds.Contains(s.SeatId) && s.Status == SeatStatus.Available)
            .ExecuteUpdateAsync(set => set
                .SetProperty(s => s.Status, SeatStatus.Held)
                .SetProperty(s => s.HoldId, holdId), cancellationToken);

    public Task ReleaseAsync(Guid holdId, CancellationToken cancellationToken) =>
        dbContext.Seats
            .Where(s => s.HoldId == holdId && s.Status == SeatStatus.Held)
            .ExecuteUpdateAsync(set => set
                .SetProperty(s => s.Status, SeatStatus.Available)
                .SetProperty(s => s.HoldId, (Guid?)null), cancellationToken);
}
