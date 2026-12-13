using Microsoft.Extensions.Hosting;

namespace BuildingBlocks.Infrastructure.Firebase;

public static class FirebaseEnvironmentHelper
{
    public static string ResolveEnvironment(IHostEnvironment hostEnvironment, string? configuredOverride = null)
    {
        if (!string.IsNullOrWhiteSpace(configuredOverride))
        {
            var normalized = configuredOverride.Trim().ToLowerInvariant();
            if (normalized is "development" or "production")
                return normalized;
        }

        return hostEnvironment.IsProduction() ? "production" : "development";
    }

    public static string FormatUid(Guid userId, string firebaseEnvironment)
    {
        var prefix = firebaseEnvironment == "production" ? "prod_" : "dev_";
        return $"{prefix}{userId:D}";
    }
}
