using Microsoft.EntityFrameworkCore;
using QRCoder;
using Ticketing.BuildingBlocks.Messaging;
using Ticketing.Contracts.Booking;
using Ticketing.Contracts.Ticketing;
using Tickets.Api.Domain;
using Tickets.Api.Persistence;

namespace Tickets.Api.Tickets;

public sealed record TicketResponse(
    Guid Id, Guid OrderId, string EventName, DateTimeOffset StartsAt, string SeatId, string SectionCode,
    decimal Price, string Code, string QrCodeDataUri);

public sealed class TicketService(TicketsDbContext dbContext, TicketCodeSigner signer, TimeProvider timeProvider)
{
    public async Task IssueForOrderAsync(OrderConfirmed order, CancellationToken cancellationToken)
    {
        if (await dbContext.Tickets.AnyAsync(t => t.OrderId == order.OrderId, cancellationToken))
            return;

        var now = timeProvider.GetUtcNow();
        var tickets = order.Seats
            .Select(seat => Ticket.Issue(
                order.OrderId, order.UserId, order.EventId, order.EventName, order.StartsAt,
                seat.SeatId, seat.SectionCode, seat.Price, now))
            .ToList();

        dbContext.Tickets.AddRange(tickets);
        dbContext.OutboxMessages.Add(OutboxMessage.From(
            new TicketsIssued(order.OrderId, order.UserId, tickets.Select(t => t.Id).ToList(), now)));
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TicketResponse>> GetForUserAsync(string userId, CancellationToken cancellationToken)
    {
        var tickets = await dbContext.Tickets.AsNoTracking()
            .Where(t => t.UserId == userId)
            .OrderBy(t => t.StartsAt).ThenBy(t => t.SeatId)
            .ToListAsync(cancellationToken);

        return tickets.Select(ToResponse).ToList();
    }

    private TicketResponse ToResponse(Ticket ticket)
    {
        var code = signer.CreateCode(ticket.Id);
        return new TicketResponse(
            ticket.Id, ticket.OrderId, ticket.EventName, ticket.StartsAt, ticket.SeatId, ticket.SectionCode,
            ticket.Price, code, ToQrDataUri(code));
    }

    private static string ToQrDataUri(string code)
    {
        using var data = QRCodeGenerator.GenerateQrCode(code, QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(data).GetGraphic(pixelsPerModule: 6);
        return $"data:image/png;base64,{Convert.ToBase64String(png)}";
    }
}
