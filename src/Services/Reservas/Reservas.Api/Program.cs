using System.Security.Claims;
using System.Text.Json;

using BuildingBlocks.Authentication;
using BuildingBlocks.Observabilidade;

var builder = WebApplication.CreateBuilder(args);

builder.AddObservabilidade();
builder.AddBuyerAuthentication();

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddHttpClient("catalogo", client =>
{
    var url = builder.Configuration["Servicos:Catalogo"]
        ?? throw new InvalidOperationException("Configuracao 'Servicos:Catalogo' nao encontrada.");
    client.BaseAddress = new Uri(url);
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/buyers/me", (ClaimsPrincipal user) => Results.Ok(new { buyerId = user.GetBuyerId() }))
    .WithName("GetCurrentBuyer")
    .WithSummary("Returns the buyer identified by the token")
    .RequireBuyer();

// Diagnostico de trace distribuido: Reservas -> Catalogo deve aparecer como um unico trace.
app.MapGet("/diagnostico/catalogo", async (IHttpClientFactory httpClientFactory, ILogger<Program> logger, CancellationToken ct) =>
{
    logger.LogInformation("Chamando o Catalogo para diagnostico de trace");
    var catalogo = await httpClientFactory.CreateClient("catalogo").GetFromJsonAsync<JsonElement>("/ping", ct);
    return Results.Ok(new { servico = "reservas", status = "ok", catalogo });
});

var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

app.MapGet("/weatherforecast", () =>
{
    var forecast = Enumerable.Range(1, 5).Select(index =>
        new WeatherForecast
        (
            DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
            Random.Shared.Next(-20, 55),
            summaries[Random.Shared.Next(summaries.Length)]
        ))
        .ToArray();
    return forecast;
})
.WithName("GetWeatherForecast");

app.Run();

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}