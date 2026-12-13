using System.Security.Claims;
using Modules.Identity.Domain.Entities;

namespace Modules.Identity.Application.Abstractions;

public interface ITokenService
{
    (string AccessToken, string RefreshToken, DateTime ExpiresAt) GenerateTokens(User user);
    ClaimsPrincipal? GetPrincipalFromExpiredToken(string token);
}

public interface ISmsSender
{
    Task SendAsync(string phoneNumber, string message, CancellationToken cancellationToken = default);
}

public interface ISmsOtpService
{
    Task<string> SendOtpAsync(string phoneNumber, string purpose, CancellationToken cancellationToken = default);
    Task<bool> VerifyOtpAsync(string phoneNumber, string code, string purpose, CancellationToken cancellationToken = default);
}

public interface IFirebaseTokenService
{
    Task<string> CreateCustomTokenAsync(
        User user,
        CancellationToken cancellationToken = default);

    Task<string> CreateCustomTokenAsync(
        Guid userId,
        IDictionary<string, object>? claims = null,
        CancellationToken cancellationToken = default);

    Task RevokeTokensAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}

public interface IFirestoreChatUserSyncService
{
    Task SyncUserStatusAsync(
        User user,
        bool isActive,
        CancellationToken cancellationToken = default);
}
