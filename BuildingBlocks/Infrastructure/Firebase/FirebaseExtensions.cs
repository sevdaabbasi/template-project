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
        services.AddHttpClient();
        services.AddScoped<IFirestoreRestClient, FirestoreRestClient>();

        var options = section.Get<FirebaseOptions>() ?? new FirebaseOptions();

        if (FirebaseApp.DefaultInstance is not null)
            return services;

        ServiceAccountCredential? serviceAccount = null;

        if (!string.IsNullOrWhiteSpace(options.CredentialsJson))
        {
            serviceAccount = CredentialFactory.FromJson<ServiceAccountCredential>(options.CredentialsJson);
        }
        else if (!string.IsNullOrWhiteSpace(options.CredentialsPath))
        {
            if (!File.Exists(options.CredentialsPath))
                throw new FileNotFoundException($"Firebase kimlik dosyası bulunamadı: {options.CredentialsPath}");

            serviceAccount = CredentialFactory.FromFile<ServiceAccountCredential>(options.CredentialsPath);
        }

        if (serviceAccount is not null)
        {
            var projectId = string.IsNullOrWhiteSpace(options.ProjectId)
                ? serviceAccount.ProjectId
                : options.ProjectId;

            FirebaseApp.Create(new AppOptions
            {
                Credential = serviceAccount.ToGoogleCredential(),
                ProjectId = string.IsNullOrWhiteSpace(projectId) ? null : projectId
            });
        }

        return services;
    }
}
