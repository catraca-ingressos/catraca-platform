using BuildingBlocks.Observabilidade;

using Catalogo.Api.Endpoints;
using Catalogo.Api.Persistence;

using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.AddObservabilidade();

builder.Services.AddSingleton(NpgsqlDataSource.Create(builder.Configuration.GetConnectionString("Postgres")!));
builder.Services.AddTransient<CatalogSeeder>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<EventReader>();
builder.Services.AddSingleton<SeatMapReader>();

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await app.Services.CreateScope().ServiceProvider.GetRequiredService<CatalogSeeder>().SeedAsync(CancellationToken.None);
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapEventEndpoints();

// Alvo do diagnostico de trace distribuido (ver /diagnostico/catalogo no Reservas).
app.MapGet("/ping", (ILogger<Program> logger) =>
{
    logger.LogInformation("Ping recebido no Catalogo");
    return Results.Ok(new { servico = "catalogo", status = "ok" });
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
public partial class Program;