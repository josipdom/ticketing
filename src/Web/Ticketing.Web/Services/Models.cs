namespace Ticketing.Web.Services;

public sealed record EventSummary(
    Guid Id, string Name, DateTimeOffset StartsAt, string Status, string VenueName, string City, decimal? PriceFrom);

public sealed record SeatMap(
    Guid EventId, string EventName, DateTimeOffset StartsAt, string VenueName, IReadOnlyList<SeatMapSection> Sections);

public sealed record SeatMapSection(string Code, string Name, decimal Price, IReadOnlyList<SeatMapRow> Rows);

public sealed record SeatMapRow(int Number, IReadOnlyList<string> SeatIds);

public sealed record SeatAvailability(string SeatId, string Status);

public sealed record Hold(Guid Id, Guid EventId, IReadOnlyList<string> SeatIds, DateTimeOffset ExpiresAt, string Status, decimal Total);

public sealed record Order(
    Guid Id,
    Guid EventId,
    string Status,
    decimal Total,
    string Currency,
    IReadOnlyList<OrderLine> Lines,
    DateTimeOffset CreatedAt,
    DateTimeOffset PaymentDeadline,
    string? CancellationReason);

public sealed record OrderLine(string SeatId, string SectionCode, decimal Price);

public sealed record Payment(Guid Id, Guid OrderId, decimal Amount, string Currency, string Status, string? FailureReason);

public sealed record Ticket(
    Guid Id, Guid OrderId, string EventName, DateTimeOffset StartsAt, string SeatId, string SectionCode,
    decimal Price, string Code, string QrCodeDataUri);

public sealed record ApiResult<T>(T? Value, string? Error)
{
    public bool IsSuccess => Error is null;
}
