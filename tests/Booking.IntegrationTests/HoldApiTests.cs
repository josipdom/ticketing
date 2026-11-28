using System.Net;
using System.Net.Http.Json;
using Booking.Application.Holds;

namespace Booking.IntegrationTests;

[Collection(ApiCollection.Name)]
public class HoldApiTests(BookingApiFactory factory)
{
    [Fact]
    public async Task ManyUsersHoldTheSameSeatAtOnce_ExactlyOneWins()
    {
        var eventId = await factory.SeedEventAsync("A-1-1", "A-1-2");
        var request = new CreateHoldRequest(eventId, ["A-1-1"]);

        var responses = await Task.WhenAll(Enumerable.Range(1, 20).Select(user =>
            factory.CreateUserClient($"user-{user}").PostAsJsonAsync("/holds", request)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(19, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal("Held", await GetSeatStatusAsync(eventId, "A-1-1"));
    }

    [Fact]
    public async Task OverlappingHolds_SecondFailsAndLeavesItsFreeSeatAvailable()
    {
        var eventId = await factory.SeedEventAsync("A-1-1", "A-1-2", "A-1-3");
        await factory.CreateUserClient("alice").PostAsJsonAsync("/holds", new CreateHoldRequest(eventId, ["A-1-2"]));

        var response = await factory.CreateUserClient("bob")
            .PostAsJsonAsync("/holds", new CreateHoldRequest(eventId, ["A-1-2", "A-1-3"]));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Available", await GetSeatStatusAsync(eventId, "A-1-3"));
    }

    [Fact]
    public async Task SecondActiveHoldForSameEvent_ReturnsConflict()
    {
        var eventId = await factory.SeedEventAsync("A-1-1", "A-1-2");
        var alice = factory.CreateUserClient("alice");
        await alice.PostAsJsonAsync("/holds", new CreateHoldRequest(eventId, ["A-1-1"]));

        var response = await alice.PostAsJsonAsync("/holds", new CreateHoldRequest(eventId, ["A-1-2"]));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task ReleaseHold_MakesSeatsAvailableAgain()
    {
        var eventId = await factory.SeedEventAsync("A-1-1");
        var alice = factory.CreateUserClient("alice");
        var created = await alice.PostAsJsonAsync("/holds", new CreateHoldRequest(eventId, ["A-1-1"]));
        var hold = await created.Content.ReadFromJsonAsync<HoldResponse>();

        var response = await alice.DeleteAsync($"/holds/{hold!.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("Available", await GetSeatStatusAsync(eventId, "A-1-1"));
    }

    [Fact]
    public async Task ReleaseHold_OfAnotherUser_ReturnsNotFound()
    {
        var eventId = await factory.SeedEventAsync("A-1-1");
        var created = await factory.CreateUserClient("alice").PostAsJsonAsync("/holds", new CreateHoldRequest(eventId, ["A-1-1"]));
        var hold = await created.Content.ReadFromJsonAsync<HoldResponse>();

        var response = await factory.CreateUserClient("bob").DeleteAsync($"/holds/{hold!.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Held", await GetSeatStatusAsync(eventId, "A-1-1"));
    }

    [Fact]
    public async Task ExpiredHold_IsReleasedByExpiryJob()
    {
        var eventId = await factory.SeedEventAsync("A-1-1");
        await factory.CreateUserClient("alice").PostAsJsonAsync("/holds", new CreateHoldRequest(eventId, ["A-1-1"]));

        // Advancing the fake clock also fires the job's timer, so the job runs in the background.
        factory.Clock.Advance(TimeSpan.FromMinutes(11));

        Assert.True(await WaitForSeatStatusAsync(eventId, "A-1-1", "Available"));
    }

    [Fact]
    public async Task CreateHold_WithoutToken_ReturnsUnauthorized()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/holds", new CreateHoldRequest(Guid.NewGuid(), ["A-1-1"]));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<bool> WaitForSeatStatusAsync(Guid eventId, string seatId, string expected)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            if (await GetSeatStatusAsync(eventId, seatId) == expected)
                return true;
            await Task.Delay(100);
        }

        return false;
    }

    private async Task<string> GetSeatStatusAsync(Guid eventId, string seatId)
    {
        var seats = await factory.CreateClient().GetFromJsonAsync<List<SeatAvailabilityResponse>>($"/events/{eventId}/seats");
        return seats!.Single(s => s.SeatId == seatId).Status;
    }
}
