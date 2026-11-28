namespace Ticketing.Web.Services;

public sealed record EventSummary(
    Guid Id, string Name, DateTimeOffset StartsAt, string Status, string VenueName, string City, decimal? PriceFrom);

public sealed record SeatMap(
    Guid EventId, string EventName, DateTimeOffset StartsAt, string VenueName, IReadOnlyList<SeatMapSection> Sections);

public sealed record SeatMapSection(string Code, string Name, decimal Price, IReadOnlyList<SeatMapRow> Rows);

public sealed record SeatMapRow(int Number, IReadOnlyList<string> SeatIds);

public sealed record SeatAvailability(string SeatId, string Status);

public sealed record Hold(Guid Id, Guid EventId, IReadOnlyList<string> SeatIds, DateTimeOffset ExpiresAt, string Status, decimal Total);


public sealed record ApiResult<T>(T? Value, string? Error)
{
    public bool IsSuccess => Error is null;
}
