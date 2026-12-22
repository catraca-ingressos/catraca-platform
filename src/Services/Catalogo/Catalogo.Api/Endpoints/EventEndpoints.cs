using Catalogo.Api.Persistence;

namespace Catalogo.Api.Endpoints;

public static class EventEndpoints
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public static IEndpointRouteBuilder MapEventEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/events", ListUpcomingEvents)
            .WithName("ListUpcomingEvents")
            .WithSummary("Lists upcoming events")
            .WithDescription(
                "Returns the events that have not started yet (id, name, venue and start date), ordered by start date. " +
                $"Paginated: 'limit' defaults to {DefaultLimit} and is capped at {MaxLimit}. " +
                "To get the next page, send the 'nextCursor' of the previous page as 'cursor'; it is null on the last page.")
            .Produces<EventPageResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        routes.MapGet("/events/{eventId:guid}/seats", GetSeatMap)
            .WithName("GetSeatMap")
            .WithSummary("Shows the seat map of an event")
            .WithDescription(
                "Returns every seat of the event with its status: 'available', 'reserved' or 'sold'. " +
                "The status is read straight from the database on every call, so a new reservation shows up right away.")
            .Produces<SeatMapResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return routes;
    }

    private static async Task<IResult> GetSeatMap(
        Guid eventId,
        SeatMapReader seatMapReader,
        CancellationToken cancellationToken)
    {
        var seats = await seatMapReader.GetSeatsAsync(eventId, cancellationToken);
        if (seats is null)
            return Results.Problem("Event not found.", statusCode: StatusCodes.Status404NotFound);

        return Results.Ok(new SeatMapResponse(eventId, seats.Select(SeatResponse.From).ToList()));
    }

    private static async Task<IResult> ListUpcomingEvents(
        EventReader eventReader,
        CancellationToken cancellationToken,
        int? limit = null,
        string? cursor = null)
    {
        if (limit < 1)
            return Results.Problem("'limit' must be at least 1.", statusCode: StatusCodes.Status400BadRequest);

        EventCursor? after = null;
        if (cursor is not null && !EventCursor.TryParse(cursor, out after))
            return Results.Problem("'cursor' is invalid.", statusCode: StatusCodes.Status400BadRequest);

        var pageSize = Math.Min(limit ?? DefaultLimit, MaxLimit);
        var page = await eventReader.ListUpcomingAsync(pageSize, after, cancellationToken);

        return Results.Ok(new EventPageResponse(
            page.Events.Select(EventResponse.From).ToList(),
            page.NextCursor?.Encode()));
    }
}