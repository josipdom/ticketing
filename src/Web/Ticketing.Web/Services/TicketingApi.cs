using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Ticketing.Web.Services;

// All calls go to the gateway, which routes /api/catalog and /api/booking to the services.
public sealed class TicketingApi(IHttpClientFactory httpClientFactory)
{
    public const string PublicClient = "public";
    public const string AuthorizedClient = "authorized";

    private HttpClient Public => httpClientFactory.CreateClient(PublicClient);
    private HttpClient Authorized => httpClientFactory.CreateClient(AuthorizedClient);

    public async Task<IReadOnlyList<EventSummary>> GetEventsAsync() =>
        await Public.GetFromJsonAsync<List<EventSummary>>("api/catalog/events") ?? [];

    public Task<SeatMap?> GetSeatMapAsync(Guid eventId) =>
        Public.GetFromJsonAsync<SeatMap>($"api/catalog/events/{eventId}/seat-map");

    public async Task<IReadOnlyList<SeatAvailability>> GetAvailabilityAsync(Guid eventId) =>
        await Public.GetFromJsonAsync<List<SeatAvailability>>($"api/booking/events/{eventId}/seats") ?? [];

    public async Task<Hold?> GetCurrentHoldAsync(Guid eventId)
    {
        var response = await Authorized.GetAsync($"api/booking/holds/current?eventId={eventId}");
        if (response.StatusCode == HttpStatusCode.NoContent)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Hold>();
    }

    public async Task<ApiResult<Hold>> CreateHoldAsync(Guid eventId, IReadOnlyCollection<string> seatIds)
    {
        var response = await Authorized.PostAsJsonAsync("api/booking/holds", new { eventId, seatIds });
        if (!response.IsSuccessStatusCode)
            return new ApiResult<Hold>(null, await ReadErrorAsync(response));

        return new ApiResult<Hold>(await response.Content.ReadFromJsonAsync<Hold>(), null);
    }

    public async Task<string?> ReleaseHoldAsync(Guid holdId)
    {
        var response = await Authorized.DeleteAsync($"api/booking/holds/{holdId}");
        return response.IsSuccessStatusCode ? null : await ReadErrorAsync(response);
    }

    public async Task<ApiResult<Order>> PlaceOrderAsync(Guid holdId, string idempotencyKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "api/booking/orders") { Content = JsonContent.Create(new { holdId }) };
        request.Headers.Add("Idempotency-Key", idempotencyKey);

        var response = await Authorized.SendAsync(request);
        if (!response.IsSuccessStatusCode)
            return new ApiResult<Order>(null, await ReadErrorAsync(response));

        return new ApiResult<Order>(await response.Content.ReadFromJsonAsync<Order>(), null);
    }

    public Task<Order?> GetOrderAsync(Guid orderId) =>
        Authorized.GetFromJsonAsync<Order>($"api/booking/orders/{orderId}");

    // The payment is created from the OrderPlaced event a moment after the order, so 404 means "not yet".
    public async Task<Payment?> GetPaymentForOrderAsync(Guid orderId)
    {
        var response = await Authorized.GetAsync($"api/payments/by-order/{orderId}");
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Payment>();
    }

    public async Task<ApiResult<Payment>> ConfirmPaymentAsync(Guid paymentId, string paymentMethod)
    {
        var response = await Authorized.PostAsJsonAsync($"api/payments/{paymentId}/confirm", new { paymentMethod });
        if (!response.IsSuccessStatusCode)
            return new ApiResult<Payment>(null, await ReadErrorAsync(response));

        return new ApiResult<Payment>(await response.Content.ReadFromJsonAsync<Payment>(), null);
    }

    public async Task<IReadOnlyList<Ticket>> GetTicketsAsync() =>
        await Authorized.GetFromJsonAsync<List<Ticket>>("api/tickets") ?? [];

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
            return "Too many attempts. Please wait a moment.";

        try
        {
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
            if (problem.TryGetProperty("detail", out var detail) && detail.GetString() is { } message)
                return message;
        }
        catch (JsonException)
        {
        }

        return $"Request failed ({(int)response.StatusCode}).";
    }
}
