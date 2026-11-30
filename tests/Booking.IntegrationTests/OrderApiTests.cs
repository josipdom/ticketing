using System.Net;
using System.Net.Http.Json;
using Booking.Application.Holds;
using Booking.Application.Orders;
using Booking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Ticketing.BuildingBlocks.Messaging;
using Ticketing.Contracts.Payments;

namespace Booking.IntegrationTests;

[Collection(ApiCollection.Name)]
public class OrderApiTests(BookingApiFactory factory)
{
    [Fact]
    public async Task PlaceOrder_SameIdempotencyKeyTwice_ReturnsTheSameOrder()
    {
        var (alice, holdId) = await HoldSeatAsync("A-1-1");
        var key = Guid.NewGuid().ToString();

        var first = await PlaceOrderAsync(alice, holdId, key);
        var second = await PlaceOrderAsync(alice, holdId, key);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(
            (await first.Content.ReadFromJsonAsync<OrderResponse>())!.Id,
            (await second.Content.ReadFromJsonAsync<OrderResponse>())!.Id);
    }

    [Fact]
    public async Task PlaceOrder_WithoutIdempotencyKey_ReturnsBadRequest()
    {
        var (alice, holdId) = await HoldSeatAsync("A-1-1");

        var response = await alice.PostAsJsonAsync("/orders", new PlaceOrderRequest(holdId));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PaymentSucceededDeliveredTwice_ConfirmsOrderOnce()
    {
        var (alice, holdId) = await HoldSeatAsync("A-1-1");
        var order = await (await PlaceOrderAsync(alice, holdId, Guid.NewGuid().ToString())).Content.ReadFromJsonAsync<OrderResponse>();
        var message = new PaymentSucceeded(Guid.NewGuid(), order!.Id, order.Total, factory.Clock.GetUtcNow());
        var messageId = Guid.NewGuid();

        await factory.PublishAsync(message, messageId);
        await factory.PublishAsync(message, messageId);

        Assert.True(await WaitForOrderStatusAsync(alice, order.Id, "Confirmed"));
        Assert.Equal(1, await CountOutboxMessagesAsync("OrderConfirmed", order.Id));
    }

    [Fact]
    public async Task PaymentArrivesAfterOrderExpired_OrderGoesToRefunding()
    {
        var (alice, holdId) = await HoldSeatAsync("A-1-1");
        var order = await (await PlaceOrderAsync(alice, holdId, Guid.NewGuid().ToString())).Content.ReadFromJsonAsync<OrderResponse>();
        factory.Clock.Advance(TimeSpan.FromMinutes(11));
        Assert.True(await WaitForOrderStatusAsync(alice, order!.Id, "Cancelled"));

        await factory.PublishAsync(new PaymentSucceeded(Guid.NewGuid(), order.Id, order.Total, factory.Clock.GetUtcNow()), Guid.NewGuid());

        Assert.True(await WaitForOrderStatusAsync(alice, order.Id, "Refunding"));
        Assert.Equal(1, await CountOutboxMessagesAsync("RefundRequested", order.Id));
    }

    private async Task<(HttpClient Client, Guid HoldId)> HoldSeatAsync(string seatId)
    {
        var eventId = await factory.SeedEventAsync(seatId);
        var client = factory.CreateUserClient($"user-{Guid.NewGuid()}");
        var response = await client.PostAsJsonAsync("/holds", new CreateHoldRequest(eventId, [seatId]));
        var hold = await response.Content.ReadFromJsonAsync<HoldResponse>();
        return (client, hold!.Id);
    }

    private static Task<HttpResponseMessage> PlaceOrderAsync(HttpClient client, Guid holdId, string idempotencyKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/orders") { Content = JsonContent.Create(new PlaceOrderRequest(holdId)) };
        request.Headers.Add("Idempotency-Key", idempotencyKey);
        return client.SendAsync(request);
    }

    private static async Task<bool> WaitForOrderStatusAsync(HttpClient client, Guid orderId, string expected)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            var order = await client.GetFromJsonAsync<OrderResponse>($"/orders/{orderId}");
            if (order!.Status == expected)
                return true;
            await Task.Delay(100);
        }

        return false;
    }

    private async Task<int> CountOutboxMessagesAsync(string type, Guid orderId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BookingDbContext>();
        var payloads = await dbContext.Set<OutboxMessage>().Where(m => m.Type == type).Select(m => m.Payload).ToListAsync();
        return payloads.Count(payload => payload.Contains(orderId.ToString()));
    }
}
