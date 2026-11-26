using Booking.Application.Abstractions;
using Booking.Application.Exceptions;
using Booking.Domain;
using FluentValidation;
using Microsoft.Extensions.Options;

namespace Booking.Application.Holds;

public sealed class HoldService(
    IEventRepository events,
    IHoldRepository holds,
    ISeatInventory seats,
    IUnitOfWork unitOfWork,
    ISeatNotifier notifier,
    IValidator<CreateHoldRequest> validator,
    IOptions<HoldOptions> options,
    TimeProvider timeProvider)
{
    private const int ExpiryBatchSize = 100;

    public async Task<HoldResponse> CreateHoldAsync(string userId, CreateHoldRequest request, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        var @event = await events.GetAsync(request.EventId, cancellationToken)
            ?? throw new NotFoundException($"Event {request.EventId} was not found.");
        var now = timeProvider.GetUtcNow();
        var hold = Hold.Create(userId, @event, request.SeatIds.ToList(), now, options.Value.Duration);
        var expired = new List<Hold>();

        await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            // The expiry job runs every few seconds. A hold that is past its time but not yet
            // processed must not block the user from holding again.
            var existing = await holds.GetActiveAsync(@event.Id, userId, ct);
            if (existing is not null)
            {
                if (!existing.IsExpiredAt(now))
                    throw new ActiveHoldExistsException();

                await ExpireAsync(existing, now, ct);
                expired.Add(existing);
            }

            holds.Add(hold);
            await unitOfWork.SaveChangesAsync(ct);

            var claimed = await seats.ClaimAsync(@event.Id, hold.SeatIds, hold.Id, ct);
            if (claimed != hold.SeatIds.Count)
                throw new SeatsUnavailableException();
        }, cancellationToken);

        await NotifyReleasedAsync(expired, cancellationToken);
        await notifier.SeatsChangedAsync(@event.Id, hold.SeatIds, SeatStatus.Held, cancellationToken);

        return await ToResponseAsync(hold, cancellationToken);
    }

    public async Task ReleaseHoldAsync(string userId, Guid holdId, CancellationToken cancellationToken)
    {
        var hold = await holds.GetAsync(holdId, cancellationToken);

        // Someone else's hold looks the same as a missing one, so IDs cannot be probed.
        if (hold is null || hold.UserId != userId)
            throw new NotFoundException($"Hold {holdId} was not found.");

        await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            hold.Release();
            await seats.ReleaseAsync(hold.Id, ct);
            await unitOfWork.SaveChangesAsync(ct);
        }, cancellationToken);

        await notifier.SeatsChangedAsync(hold.EventId, hold.SeatIds, SeatStatus.Available, cancellationToken);
    }

    public async Task<HoldResponse?> GetActiveHoldAsync(string userId, Guid eventId, CancellationToken cancellationToken)
    {
        var hold = await holds.GetActiveAsync(eventId, userId, cancellationToken);
        if (hold is null || hold.IsExpiredAt(timeProvider.GetUtcNow()))
            return null;

        return await ToResponseAsync(hold, cancellationToken);
    }

    public async Task<IReadOnlyList<SeatAvailabilityResponse>> GetAvailabilityAsync(Guid eventId, CancellationToken cancellationToken)
    {
        var eventSeats = await seats.GetSeatsAsync(eventId, cancellationToken);
        if (eventSeats.Count == 0)
            throw new NotFoundException($"Event {eventId} was not found.");

        return eventSeats.Select(s => new SeatAvailabilityResponse(s.SeatId, s.Status.ToString())).ToList();
    }

    public async Task<int> ExpireDueHoldsAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        IReadOnlyList<Hold> expired = [];

        await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            expired = await holds.LockExpiredAsync(now, ExpiryBatchSize, ct);
            foreach (var hold in expired)
                await ExpireAsync(hold, now, ct);

            await unitOfWork.SaveChangesAsync(ct);
        }, cancellationToken);

        await NotifyReleasedAsync(expired, cancellationToken);
        return expired.Count;
    }

    private async Task ExpireAsync(Hold hold, DateTimeOffset now, CancellationToken cancellationToken)
    {
        hold.Expire(now);
        await seats.ReleaseAsync(hold.Id, cancellationToken);
    }

    // Notifications are sent after commit. If the process dies in between, clients still get the
    // correct state on their next load; the live update is a convenience, not the source of truth.
    private async Task NotifyReleasedAsync(IEnumerable<Hold> released, CancellationToken cancellationToken)
    {
        foreach (var hold in released)
            await notifier.SeatsChangedAsync(hold.EventId, hold.SeatIds, SeatStatus.Available, cancellationToken);
    }

    private async Task<HoldResponse> ToResponseAsync(Hold hold, CancellationToken cancellationToken)
    {
        var eventSeats = await seats.GetSeatsAsync(hold.EventId, cancellationToken);
        var total = eventSeats.Where(s => hold.SeatIds.Contains(s.SeatId)).Sum(s => s.Price);

        return new HoldResponse(hold.Id, hold.EventId, hold.SeatIds, hold.ExpiresAt, hold.Status.ToString(), total);
    }
}
