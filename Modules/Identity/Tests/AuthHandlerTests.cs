using System.Security.Claims;
using BuildingBlocks.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Modules.Identity.Application.Abstractions;
using Modules.Identity.Application.DTOs;
using Modules.Identity.Application.Features.Auth;
using Modules.Identity.Domain.Entities;
using Modules.Identity.Domain.Enums;
using Modules.Identity.Infrastructure.Persistence;
using NUnit.Framework;

namespace Modules.Identity.Tests;

[TestFixture]
public class AuthHandlerTests
{
    private sealed class FakeSmsOtpService : ISmsOtpService
    {
        public Task<string> SendOtpAsync(string phoneNumber, string purpose, CancellationToken cancellationToken = default)
            => Task.FromResult("12345");

        public Task<bool> VerifyOtpAsync(string phoneNumber, string code, string purpose, CancellationToken cancellationToken = default)
            => Task.FromResult(code == "12345");
    }

    private sealed class FakeTokenService : ITokenService
    {
        private readonly Guid _userId;

        public FakeTokenService(Guid userId) => _userId = userId;

        public (string AccessToken, string RefreshToken, DateTime ExpiresAt) GenerateTokens(User user)
            => ($"jwt-{user.Id}", $"refresh-{Guid.NewGuid():N}", DateTime.UtcNow.AddDays(1));

        public ClaimsPrincipal? GetPrincipalFromExpiredToken(string token)
            => new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, _userId.ToString()) }));
    }

    private sealed class FakeFirebaseTokenService : IFirebaseTokenService
    {
        public Task<string> CreateCustomTokenAsync(User user, CancellationToken cancellationToken = default)
            => Task.FromResult($"firebase-{user.Id}");

        public Task<string> CreateCustomTokenAsync(Guid userId, IDictionary<string, object>? claims = null, CancellationToken cancellationToken = default)
            => Task.FromResult($"firebase-{userId}");
    }

    private sealed class FakeCacheService : ICacheService
    {
        private readonly Dictionary<string, object> _store = new();

        public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
            => Task.FromResult(_store.TryGetValue(key, out var value) ? (T?)value : default);

        public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
        {
            _store[key] = value!;
            return Task.CompletedTask;
        }

        public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
        {
            _store.Remove(key);
            return Task.CompletedTask;
        }
    }

    private static IdentityDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new IdentityDbContext(options);
    }

    [Test]
    public async Task ConfirmRegister_ValidOtp_ReturnsAccessRefreshCustomTokenAndIsOnboardedFalse()
    {
        await using var db = CreateDbContext();
        var cache = new FakeCacheService();
        var draft = new PendingRegistrationDraft(
            "Ahmet",
            "Yılmaz",
            "+905551112233",
            "ahmet@example.com",
            new DateOnly(1995, 5, 20),
            Gender.Male);
        await cache.SetAsync("pending_reg:+905551112233", draft);

        var handler = new ConfirmRegisterCommandHandler(
            db,
            new FakeSmsOtpService(),
            new FakeTokenService(Guid.Empty),
            new FakeFirebaseTokenService(),
            cache);

        var result = await handler.Handle(new ConfirmRegisterCommand("05551112233", "12345"), CancellationToken.None);

        Assert.That(result.AccessToken, Does.StartWith("jwt-"));
        Assert.That(result.RefreshToken, Does.StartWith("refresh-"));
        Assert.That(result.CustomToken, Does.StartWith("firebase-"));
        Assert.That(result.IsOnboarded, Is.False);
    }

    [Test]
    public async Task Login_ValidOtp_ReturnsAccessRefreshCustomTokenAndCurrentOnboardingState()
    {
        await using var db = CreateDbContext();
        var user = User.Create("Ayşe", "Demir", "05552223344", "ayse@example.com", new DateOnly(1997, 8, 15), Gender.Female);
        user.CompleteOnboarding(34, new[] { 1 });
        await db.Users.AddAsync(user);
        await db.SaveChangesAsync();

        var handler = new LoginCommandHandler(
            db,
            new FakeSmsOtpService(),
            new FakeTokenService(user.Id),
            new FakeFirebaseTokenService());

        var result = await handler.Handle(new LoginCommand("05552223344", "12345"), CancellationToken.None);

        Assert.That(result.AccessToken, Is.EqualTo($"jwt-{user.Id}"));
        Assert.That(result.RefreshToken, Does.StartWith("refresh-"));
        Assert.That(result.CustomToken, Is.EqualTo($"firebase-{user.Id}"));
        Assert.That(result.IsOnboarded, Is.True);
    }

    [Test]
    public async Task RefreshToken_ValidTokens_ReturnsNewAccessAndRefreshToken()
    {
        await using var db = CreateDbContext();
        var user = User.Create("Ali", "Kaya", "05553334455", "ali@example.com", new DateOnly(1994, 1, 1), Gender.Male);
        user.AddRefreshToken("old-refresh-token", DateTime.UtcNow.AddDays(5));
        await db.Users.AddAsync(user);
        await db.SaveChangesAsync();

        var handler = new RefreshTokenCommandHandler(db, new FakeTokenService(user.Id));

        var result = await handler.Handle(new RefreshTokenCommand("expired-jwt", "old-refresh-token"), CancellationToken.None);

        Assert.That(result.AccessToken, Is.EqualTo($"jwt-{user.Id}"));
        Assert.That(result.RefreshToken, Is.Not.EqualTo("old-refresh-token"));
    }
}
