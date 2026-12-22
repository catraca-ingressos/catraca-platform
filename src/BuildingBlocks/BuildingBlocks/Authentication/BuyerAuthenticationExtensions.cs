using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

namespace BuildingBlocks.Authentication;

public static class BuyerAuthenticationExtensions
{
    /// <summary>
    /// Identifies the buyer of each request by a JWT signed with the development key
    /// (configuration 'Authentication:DevelopmentSigningKey', never committed).
    /// </summary>
    public static TBuilder AddBuyerAuthentication<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        var signingKey = BuyerTokenSettings.CreateSigningKey(builder.Configuration[BuyerTokenSettings.SigningKeyConfigurationKey]);

        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // Keeps the 'sub' claim name instead of mapping it to a long ClaimTypes URI.
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    IssuerSigningKey = signingKey,
                    ValidIssuer = BuyerTokenSettings.Issuer,
                    ValidAudience = BuyerTokenSettings.Audience,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });
        builder.Services.AddAuthorization();

        return builder;
    }

    public static TBuilder RequireBuyer<TBuilder>(this TBuilder endpoints)
        where TBuilder : IEndpointConventionBuilder =>
        endpoints.RequireAuthorization();

    public static Guid GetBuyerId(this ClaimsPrincipal user)
    {
        var subject = user.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return Guid.TryParse(subject, out var buyerId)
            ? buyerId
            : throw new InvalidOperationException("The token has no valid buyer id in the 'sub' claim.");
    }
}