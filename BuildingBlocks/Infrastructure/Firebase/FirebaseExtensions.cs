using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BuildingBlocks.Infrastructure.Firebase;

public static class FirebaseExtensions
{
    public static IServiceCollection AddFirebase(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(FirebaseOptions.SectionName);
        services.Configure<FirebaseOptions>(section);

        var options = section.Get<FirebaseOptions>() ?? new FirebaseOptions();

        if (FirebaseApp.DefaultInstance is not null)
            return services;

        GoogleCredential? credential = null;

        if (!string.IsNullOrWhiteSpace(options.CredentialsJson))
        {
            credential = GoogleCredential.FromJson(options.CredentialsJson);
        }
        else if (!string.IsNullOrWhiteSpace(options.CredentialsPath))
        {
            if (!File.Exists(options.CredentialsPath))
                throw new FileNotFoundException($"Firebase kimlik dosyası bulunamadı: {options.CredentialsPath}");

            credential = GoogleCredential.FromFile(options.CredentialsPath);
        }

        if (credential is not null)
        {
            FirebaseApp.Create(new AppOptions
            {
                Credential = credential,
                ProjectId = string.IsNullOrWhiteSpace(options.ProjectId) ? null : options.ProjectId
            });
        }

        return services;
    }
}
