namespace Catalog.Api.Domain;

// A rectangular block of seats. Real venues have irregular layouts; a grid keeps the demo simple
// while the seat ID format stays the same for any layout.
public sealed record Section(string Code, string Name, int Rows, int SeatsPerRow)
{
    public IEnumerable<string> SeatIdsInRow(int row) =>
        Enumerable.Range(1, SeatsPerRow).Select(seat => $"{Code}-{row}-{seat}");

    public IEnumerable<string> SeatIds() =>
        Enumerable.Range(1, Rows).SelectMany(SeatIdsInRow);
}
