using Booking.Domain;
using FluentValidation;

namespace Booking.Application.Holds;

public sealed record CreateHoldRequest(Guid EventId, IReadOnlyList<string> SeatIds);

public sealed record HoldResponse(
    Guid Id, Guid EventId, IReadOnlyList<string> SeatIds, DateTimeOffset ExpiresAt, string Status, decimal Total);

public sealed record SeatAvailabilityResponse(string SeatId, string Status);

public sealed class HoldOptions
{
    public const string SectionName = "Holds";

    public TimeSpan Duration { get; init; } = TimeSpan.FromMinutes(10);
}

public sealed class CreateHoldRequestValidator : AbstractValidator<CreateHoldRequest>
{
    public CreateHoldRequestValidator()
    {
        RuleFor(r => r.EventId).NotEmpty();
        RuleFor(r => r.SeatIds).NotEmpty().Must(ids => ids.Count <= Hold.MaxSeats)
            .WithMessage($"A hold can contain at most {Hold.MaxSeats} seats.");
        RuleForEach(r => r.SeatIds).NotEmpty().MaximumLength(20);
    }
}
