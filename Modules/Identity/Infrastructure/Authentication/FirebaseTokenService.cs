using BuildingBlocks.Infrastructure.Firebase;
using FirebaseAdmin;
using FirebaseAdmin.Auth;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Modules.Identity.Application.Abstractions;
using Modules.Identity.Domain.Entities;

namespace Modules.Identity.Infrastructure.Authentication;

public class FirebaseTokenService : IFirebaseTokenService
{
    private readonly IHostEnvironment _hostEnvironment;
    private readonly FirebaseOptions _firebaseOptions;
    private readonly ILogger<FirebaseTokenService> _logger;

    public FirebaseTokenService(
        IHostEnvironment hostEnvironment,
        IOptions<FirebaseOptions> firebaseOptions,
        ILogger<FirebaseTokenService> logger)
    {
        _hostEnvironment = hostEnvironment;
        _firebaseOptions = firebaseOptions.Value;
        _logger = logger;
    }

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

        var env = FirebaseEnvironmentHelper.ResolveEnvironment(_hostEnvironment, _firebaseOptions.Environment);
        var firebaseUid = FirebaseEnvironmentHelper.FormatUid(userId, env);

        var mergedClaims = claims is null
            ? new Dictionary<string, object>()
            : new Dictionary<string, object>(claims);
        mergedClaims["environment"] = env;

        return await FirebaseAuth.DefaultInstance.CreateCustomTokenAsync(
            firebaseUid,
            mergedClaims,
            cancellationToken);
    }

    public async Task RevokeTokensAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (FirebaseApp.DefaultInstance is null)
        {
            _logger.LogWarning("Firebase başlatılmadığı için token iptali atlandı. UserId: {UserId}", userId);
            return;
        }

        var env = FirebaseEnvironmentHelper.ResolveEnvironment(_hostEnvironment, _firebaseOptions.Environment);
        var firebaseUid = FirebaseEnvironmentHelper.FormatUid(userId, env);

        try
        {
            await FirebaseAuth.DefaultInstance.RevokeRefreshTokensAsync(firebaseUid, cancellationToken);
        }
        catch (FirebaseAuthException ex) when (ex.AuthErrorCode == AuthErrorCode.UserNotFound)
        {
            _logger.LogDebug("Firebase kullanıcısı henüz oluşturulmadığı için token iptali atlandı: {Uid}", firebaseUid);
        }
    }
}
