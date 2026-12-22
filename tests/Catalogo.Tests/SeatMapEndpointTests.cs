using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Catalogo.Tests;

[Collection(PostgresCollection.Name)]
public class SeatMapEndpointTests(PostgresFixture postgres) : IAsyncLifetime, IDisposable
{
    private readonly WebApplicationFactory<Program> _factory = new WebApplicationFactory<Program>()
        .WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Postgres", postgres.ConnectionString);
        });

    public Task InitializeAsync() => postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Shows_each_seat_as_available_reserved_or_sold()
    {
        var eventId = await CreateEventAsync();
        var seatIds = await postgres.InsertSeatsAsync(eventId, 3);
        await postgres.SetSeatStatusAsync(seatIds[1], "held");
        await postgres.SetSeatStatusAsync(seatIds[2], "sold");

        var body = await GetSeatMapAsync(eventId);

        Assert.Equal(eventId, body.GetProperty("eventId").GetGuid());
        var statuses = body.GetProperty("seats").EnumerateArray().Select(seat => seat.GetProperty("status").GetString());
        Assert.Equal(["available", "reserved", "sold"], statuses);
    }

    [Fact]
    public async Task Describes_the_position_of_each_seat()
    {
        var eventId = await CreateEventAsync();
        var seatIds = await postgres.InsertSeatsAsync(eventId, 1);

        var body = await GetSeatMapAsync(eventId);

        var seat = Assert.Single(body.GetProperty("seats").EnumerateArray());
        Assert.Equal(seatIds[0], seat.GetProperty("id").GetGuid());
        Assert.Equal("Premium", seat.GetProperty("sectorName").GetString());
        Assert.Equal("A", seat.GetProperty("row").GetString());
        Assert.Equal(1, seat.GetProperty("number").GetInt32());
        Assert.True(seat.TryGetProperty("sectorId", out _));
    }

    [Fact]
    public async Task A_new_reservation_shows_up_on_the_very_next_call()
    {
        var eventId = await CreateEventAsync();
        var seatIds = await postgres.InsertSeatsAsync(eventId, 1);
        var before = await GetSeatMapAsync(eventId);

        await postgres.SetSeatStatusAsync(seatIds[0], "held");
        var after = await GetSeatMapAsync(eventId);

        Assert.Equal("available", before.GetProperty("seats")[0].GetProperty("status").GetString());
        Assert.Equal("reserved", after.GetProperty("seats")[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task Returns_only_the_seats_of_the_requested_event()
    {
        var eventId = await CreateEventAsync();
        await postgres.InsertSeatsAsync(eventId, 2);
        var otherEventId = await CreateEventAsync();
        await postgres.InsertSeatsAsync(otherEventId, 5);

        var body = await GetSeatMapAsync(eventId);

        Assert.Equal(2, body.GetProperty("seats").GetArrayLength());
    }

    [Fact]
    public async Task Returns_an_empty_map_for_an_event_without_seats()
    {
        var eventId = await CreateEventAsync();

        var body = await GetSeatMapAsync(eventId);

        Assert.Equal(0, body.GetProperty("seats").GetArrayLength());
    }

    [Fact]
    public async Task Responds_404_for_an_unknown_event()
    {
        var response = await _factory.CreateClient().GetAsync($"/events/{Guid.NewGuid()}/seats");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Responds_a_map_of_1000_seats_in_under_200_ms()
    {
        var eventId = await CreateEventAsync();
        await postgres.InsertSeatsAsync(eventId, 1_000);
        var client = _factory.CreateClient();
        await client.GetAsync($"/events/{eventId}/seats");

        var elapsed = new List<long>();
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var stopwatch = Stopwatch.StartNew();
            var response = await client.GetAsync($"/events/{eventId}/seats");
            await response.Content.ReadAsStringAsync();
            elapsed.Add(stopwatch.ElapsedMilliseconds);
        }

        var median = elapsed.Order().ElementAt(elapsed.Count / 2);
        Assert.True(median < 200, $"Median {median} ms. Timings (ms): {string.Join(", ", elapsed)}");
    }

    private async Task<Guid> CreateEventAsync()
    {
        var eventId = Guid.NewGuid();
        await postgres.InsertEventAsync("Rock Night", DateTimeOffset.UtcNow.AddDays(10), eventId);
        return eventId;
    }

    private Task<JsonElement> GetSeatMapAsync(Guid eventId) =>
        _factory.CreateClient().GetFromJsonAsync<JsonElement>($"/events/{eventId}/seats");
}
