using System.IdentityModel.Tokens.Jwt;

using Microsoft.IdentityModel.Tokens;

namespace BuildingBlocks.Authentication;

public static class DevelopmentBuyerTokenIssuer
{
    public static string IssueToken(Guid buyerId, string signingKey, DateTimeOffset expiresAt)
    {
        var credentials = new SigningCredentials(BuyerTokenSettings.CreateSigningKey(signingKey), SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: BuyerTokenSettings.Issuer,
            audience: BuyerTokenSettings.Audience,
            claims: [new(JwtRegisteredClaimNames.Sub, buyerId.ToString())],
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}