using Booking.Domain;
using Ticketing.Contracts;

namespace Booking.Application.Abstractions;

public interface IEventRepository
{
    Task<BookableEvent?> GetAsync(Guid eventId, CancellationToken cancellationToken);
}

public interface IHoldRepository
{
    Task<Hold?> GetAsync(Guid holdId, CancellationToken cancellationToken);
    Task<Hold?> GetActiveAsync(Guid eventId, string userId, CancellationToken cancellationToken);
    void Add(Hold hold);

    // Locks the rows, so expiry running on several instances never processes the same hold twice.
    Task<IReadOnlyList<Hold>> LockExpiredAsync(DateTimeOffset now, int batchSize, CancellationToken cancellationToken);
}

public interface ISeatInventory
{
    Task<IReadOnlyList<EventSeat>> GetSeatsAsync(Guid eventId, CancellationToken cancellationToken);

    // Claims only seats that are still available and returns how many were claimed.
    // Fewer than requested means someone else was faster and the caller must roll back.
    Task<int> ClaimAsync(Guid eventId, IReadOnlyList<string> seatIds, Guid holdId, CancellationToken cancellationToken);

    Task ReleaseAsync(Guid holdId, CancellationToken cancellationToken);

    Task<IReadOnlyList<EventSeat>> GetHeldSeatsAsync(Guid holdId, CancellationToken cancellationToken);

    Task<int> MarkSoldAsync(Guid holdId, CancellationToken cancellationToken);
}

public interface IOrderRepository
{
    Task<Order?> GetAsync(Guid orderId, CancellationToken cancellationToken);
    Task<Order?> GetByIdempotencyKeyAsync(string userId, string idempotencyKey, CancellationToken cancellationToken);
    Task<IReadOnlyList<Order>> GetForUserAsync(string userId, CancellationToken cancellationToken);
    void Add(Order order);
    Task<IReadOnlyList<Order>> LockOverdueAsync(DateTimeOffset now, int batchSize, CancellationToken cancellationToken);
}

// Integration events are stored with the business change and published later (transactional outbox).
public interface IOutbox
{
    void Add(IIntegrationEvent integrationEvent);
}

public interface IUnitOfWork
{
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface ISeatNotifier
{
    Task SeatsChangedAsync(Guid eventId, IReadOnlyList<string> seatIds, SeatStatus status, CancellationToken cancellationToken);
}
