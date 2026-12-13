using FirebaseAdmin;
using FirebaseAdmin.Auth;
using Modules.Identity.Application.Abstractions;
using Modules.Identity.Domain.Entities;

namespace Modules.Identity.Infrastructure.Authentication;

public class FirebaseTokenService : IFirebaseTokenService
{
    public Task<string> CreateCustomTokenAsync(User user, CancellationToken cancellationToken = default)
    {
        var claims = new Dictionary<string, object>
        {
            ["role"] = user.Role.ToString(),
            ["is_cs_plus"] = user.IsCsPlus
        };

        return CreateCustomTokenAsync(user.Id, claims, cancellationToken);
    }

    public async Task<string> CreateCustomTokenAsync(
        Guid userId,
        IDictionary<string, object>? claims = null,
        CancellationToken cancellationToken = default)
    {
        if (FirebaseApp.DefaultInstance is null)
            throw new InvalidOperationException("Firebase başlatılmamış. Lütfen Firebase yapılandırmasını kontrol edin.");

        return await FirebaseAuth.DefaultInstance.CreateCustomTokenAsync(
            userId.ToString(),
            claims is null ? null : new Dictionary<string, object>(claims),
            cancellationToken);
    }
}
