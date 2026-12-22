using System.Net;
using System.Net.Http.Headers;

using BuildingBlocks.Authentication;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BuildingBlocks.Tests.Authentication;

// Same collection as the trace test: its tracer provider listens to every HTTP server in the process.
[Collection(HttpServersCollection.Name)]
public class BuyerAuthenticationTests
{
    private const string SigningKey = "development-signing-key-with-more-than-32-bytes";
    private const string OtherSigningKey = "another-signing-key-with-more-than-32-bytes!!";

    private static readonly Guid BuyerId = Guid.Parse("7c1e5b0e-4a62-4d0e-9d57-0b0f6a3c2a11");

    [Fact]
    public async Task Valid_token_identifies_the_buyer()
    {
        var token = DevelopmentBuyerTokenIssuer.IssueToken(BuyerId, SigningKey, DateTimeOffset.UtcNow.AddHours(1));

        var response = await GetPurchaseEndpointAsync(token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(BuyerId.ToString(), await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Request_without_token_is_unauthorized()
    {
        var response = await GetPurchaseEndpointAsync(token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("not-a-jwt")]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.e30.invalid-signature")]
    public async Task Malformed_token_is_unauthorized(string token)
    {
        var response = await GetPurchaseEndpointAsync(token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_signed_with_another_key_is_unauthorized()
    {
        var token = DevelopmentBuyerTokenIssuer.IssueToken(BuyerId, OtherSigningKey, DateTimeOffset.UtcNow.AddHours(1));

        var response = await GetPurchaseEndpointAsync(token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Expired_token_is_unauthorized()
    {
        var token = DevelopmentBuyerTokenIssuer.IssueToken(BuyerId, SigningKey, DateTimeOffset.UtcNow.AddMinutes(-5));

        var response = await GetPurchaseEndpointAsync(token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public void Service_does_not_start_without_a_signing_key()
    {
        var builder = WebApplication.CreateBuilder();

        Assert.Throws<InvalidOperationException>(() => builder.AddBuyerAuthentication());
    }

    [Fact]
    public void Service_does_not_start_with_a_short_signing_key()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration[BuyerTokenSettings.SigningKeyConfigurationKey] = "too-short";

        Assert.Throws<InvalidOperationException>(() => builder.AddBuyerAuthentication());
    }

    private static async Task<HttpResponseMessage> GetPurchaseEndpointAsync(string? token)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration[BuyerTokenSettings.SigningKeyConfigurationKey] = SigningKey;
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.AddBuyerAuthentication();

        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/purchases", (HttpContext context) => context.User.GetBuyerId().ToString()).RequireBuyer();
        await app.StartAsync();

        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        if (token is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.GetAsync("/purchases");
        await app.StopAsync();
        return response;
    }
}