using System.Text;

using Microsoft.IdentityModel.Tokens;

namespace BuildingBlocks.Authentication;

public static class BuyerTokenSettings
{
    public const string SigningKeyConfigurationKey = "Authentication:DevelopmentSigningKey";
    public const string Issuer = "catraca-development";
    public const string Audience = "catraca";

    private const int MinimumSigningKeyBytes = 32;

    public static SymmetricSecurityKey CreateSigningKey(string? signingKey)
    {
        if (string.IsNullOrWhiteSpace(signingKey))
            throw new InvalidOperationException(
                $"Configuration '{SigningKeyConfigurationKey}' not found. " +
                "Set the environment variable Authentication__DevelopmentSigningKey (see README).");

        var keyBytes = Encoding.UTF8.GetBytes(signingKey);
        if (keyBytes.Length < MinimumSigningKeyBytes)
            throw new InvalidOperationException(
                $"Configuration '{SigningKeyConfigurationKey}' must have at least {MinimumSigningKeyBytes} bytes.");

        return new SymmetricSecurityKey(keyBytes);
    }
}