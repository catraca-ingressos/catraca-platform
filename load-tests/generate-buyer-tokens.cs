#:sdk Microsoft.NET.Sdk.Web
#:project ../src/BuildingBlocks/BuildingBlocks/BuildingBlocks.csproj
#:property PublishAot=false

using System.Text.Json;

using BuildingBlocks.Authentication;

// Usage: dotnet run load-tests/generate-buyer-tokens.cs [count] [outputPath] [lifetimeInHours]
var signingKey = Environment.GetEnvironmentVariable("Authentication__DevelopmentSigningKey");
var count = args.Length > 0 ? int.Parse(args[0]) : 10_000;
var outputPath = args.Length > 1 ? args[1] : Path.Combine("load-tests", "buyer-tokens.json");
var lifetimeInHours = args.Length > 2 ? double.Parse(args[2]) : 24;

var expiresAt = DateTimeOffset.UtcNow.AddHours(lifetimeInHours);
var buyerTokens = Enumerable.Range(0, count)
    .Select(_ =>
    {
        var buyerId = Guid.NewGuid();
        return new { buyerId, token = DevelopmentBuyerTokenIssuer.IssueToken(buyerId, signingKey!, expiresAt) };
    })
    .ToList();

File.WriteAllText(outputPath, JsonSerializer.Serialize(buyerTokens));
Console.WriteLine($"{count} buyer tokens written to {outputPath}, valid until {expiresAt:u}.");
