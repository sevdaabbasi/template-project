using System.Security.Claims;
using BuildingBlocks.Application.Abstractions;
using BuildingBlocks.Infrastructure.Firebase;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Modules.Identity.Application.Abstractions;
using Modules.Identity.Application.DTOs;
using Modules.Identity.Application.Features.Admin;
using Modules.Identity.Application.Features.Auth;
using Modules.Identity.Application.Features.Users;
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
        public Guid? LastRevokedUserId { get; private set; }

        public Task<string> CreateCustomTokenAsync(User user, CancellationToken cancellationToken = default)
            => Task.FromResult($"firebase-{user.Id}");

        public Task<string> CreateCustomTokenAsync(Guid userId, IDictionary<string, object>? claims = null, CancellationToken cancellationToken = default)
            => Task.FromResult($"firebase-{userId}");

        public Task RevokeTokensAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            LastRevokedUserId = userId;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeChatUserSyncService : IFirestoreChatUserSyncService
    {
        public bool? LastSyncedIsActive { get; private set; }

        public Task SyncUserStatusAsync(User user, bool isActive, CancellationToken cancellationToken = default)
        {
            LastSyncedIsActive = isActive;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeBlacklistService : ITokenBlacklistService
    {
        public string? LastBlacklistedToken { get; private set; }

        public Task BlacklistTokenAsync(string token, TimeSpan timeToLive)
        {
            LastBlacklistedToken = token;
            return Task.CompletedTask;
        }

        public Task<bool> IsTokenBlacklistedAsync(string token) => Task.FromResult(LastBlacklistedToken == token);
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

    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public FakeHostEnvironment(string envName) => EnvironmentName = envName;
        public string EnvironmentName { get; set; }
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static IdentityDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new IdentityDbContext(options);
    }

    [Test]
    public void FirebaseEnvironmentHelper_FormatsUidAndEnvProperly()
    {
        var id = Guid.NewGuid();
        var devEnv = FirebaseEnvironmentHelper.ResolveEnvironment(new FakeHostEnvironment(Environments.Development));
        var prodEnv = FirebaseEnvironmentHelper.ResolveEnvironment(new FakeHostEnvironment(Environments.Production));

        Assert.That(devEnv, Is.EqualTo("development"));
        Assert.That(prodEnv, Is.EqualTo("production"));
        Assert.That(FirebaseEnvironmentHelper.FormatUid(id, devEnv), Is.EqualTo($"dev_{id:D}"));
        Assert.That(FirebaseEnvironmentHelper.FormatUid(id, prodEnv), Is.EqualTo($"prod_{id:D}"));
    }

    [Test]
    public async Task ConfirmRegister_ValidOtp_SyncsChatUserAndReturnsTokens()
    {
        await using var db = CreateDbContext();
        var cache = new FakeCacheService();
        var sync = new FakeChatUserSyncService();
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
            sync,
            cache);

        var result = await handler.Handle(new ConfirmRegisterCommand("05551112233", "12345"), CancellationToken.None);

        Assert.That(result.AccessToken, Does.StartWith("jwt-"));
        Assert.That(result.RefreshToken, Does.StartWith("refresh-"));
        Assert.That(result.CustomToken, Does.StartWith("firebase-"));
        Assert.That(result.IsOnboarded, Is.False);
        Assert.That(sync.LastSyncedIsActive, Is.True);
    }

    [Test]
    public async Task Login_ValidOtp_SyncsChatUserAndReturnsOnboardingState()
    {
        await using var db = CreateDbContext();
        var user = User.Create("Ayşe", "Demir", "05552223344", "ayse@example.com", new DateOnly(1997, 8, 15), Gender.Female);
        user.CompleteOnboarding(34, new[] { 1 });
        await db.Users.AddAsync(user);
        await db.SaveChangesAsync();

        var sync = new FakeChatUserSyncService();
        var handler = new LoginCommandHandler(
            db,
            new FakeSmsOtpService(),
            new FakeTokenService(user.Id),
            new FakeFirebaseTokenService(),
            sync);

        var result = await handler.Handle(new LoginCommand("05552223344", "12345"), CancellationToken.None);

        Assert.That(result.AccessToken, Is.EqualTo($"jwt-{user.Id}"));
        Assert.That(result.CustomToken, Is.EqualTo($"firebase-{user.Id}"));
        Assert.That(result.IsOnboarded, Is.True);
        Assert.That(sync.LastSyncedIsActive, Is.True);
    }

    [Test]
    public async Task Logout_RevokesRefreshAndFirebaseTokens()
    {
        await using var db = CreateDbContext();
        var user = User.Create("Ali", "Kaya", "05553334455", "ali@example.com", new DateOnly(1994, 1, 1), Gender.Male);
        user.AddRefreshToken("refresh-1", DateTime.UtcNow.AddDays(5));
        await db.Users.AddAsync(user);
        await db.SaveChangesAsync();

        var firebase = new FakeFirebaseTokenService();
        var blacklist = new FakeBlacklistService();
        var handler = new LogoutCommandHandler(db, blacklist, firebase);

        await handler.Handle(new LogoutCommand(user.Id, "jwt-token", "refresh-1"), CancellationToken.None);

        Assert.That(blacklist.LastBlacklistedToken, Is.EqualTo("jwt-token"));
        Assert.That(firebase.LastRevokedUserId, Is.EqualTo(user.Id));
        var storedToken = await db.RefreshTokens.FirstAsync();
        Assert.That(storedToken.IsActive, Is.False);
    }

    [Test]
    public async Task BlockUser_RemovesExistingFollowsAndPreventsFollow()
    {
        await using var db = CreateDbContext();
        var userA = User.Create("Ahmet", "A", "05551110001", "a@example.com", new DateOnly(1995, 1, 1), Gender.Male);
        var userB = User.Create("Ayşe", "B", "05551110002", "b@example.com", new DateOnly(1996, 1, 1), Gender.Female);
        await db.Users.AddRangeAsync(userA, userB);
        await db.SaveChangesAsync();

        var followHandler = new FollowUserCommandHandler(db);
        await followHandler.Handle(new FollowUserCommand(userA.Id, userB.Id), CancellationToken.None);
        Assert.That(userA.FollowingCount, Is.EqualTo(1));
        Assert.That(userB.FollowersCount, Is.EqualTo(1));

        var blockHandler = new BlockUserCommandHandler(db);
        var blocked = await blockHandler.Handle(new BlockUserCommand(userA.Id, userB.Id), CancellationToken.None);

        Assert.That(blocked, Is.True);
        Assert.That(userA.FollowingCount, Is.EqualTo(0));
        Assert.That(userB.FollowersCount, Is.EqualTo(0));
        Assert.ThrowsAsync<InvalidOperationException>(() =>
            followHandler.Handle(new FollowUserCommand(userB.Id, userA.Id), CancellationToken.None));
    }

    [Test]
    public async Task DeactivateAndDeleteAccount_RevokeAndAnonymize()
    {
        await using var db = CreateDbContext();
        var user = User.Create("Mehmet", "K", "05551110003", "m@example.com", new DateOnly(1990, 1, 1), Gender.Male);
        user.AddRefreshToken("rt-1", DateTime.UtcNow.AddDays(5));
        await db.Users.AddAsync(user);
        await db.SaveChangesAsync();

        var firebase = new FakeFirebaseTokenService();
        var sync = new FakeChatUserSyncService();
        var blacklist = new FakeBlacklistService();

        var deactivate = new DeactivateAccountCommandHandler(db, blacklist, firebase, sync);
        await deactivate.Handle(new DeactivateAccountCommand(user.Id, "jwt-1"), CancellationToken.None);

        Assert.That(user.IsActive, Is.False);
        Assert.That(user.DeactivatedAt, Is.Not.Null);
        Assert.That(sync.LastSyncedIsActive, Is.False);

        var delete = new DeleteAccountCommandHandler(db, blacklist, firebase, sync);
        await delete.Handle(new DeleteAccountCommand(user.Id, "jwt-2"), CancellationToken.None);

        Assert.That(user.IsDeleted, Is.True);
        Assert.That(user.Email, Does.EndWith("@deleted.local"));
        Assert.That(firebase.LastRevokedUserId, Is.EqualTo(user.Id));
    }

    [Test]
    public async Task AdminManagement_UpdatesRoleAndReviewsReport()
    {
        await using var db = CreateDbContext();
        var admin = User.Create("Admin", "User", "05551110004", "admin@example.com", new DateOnly(1990, 1, 1), Gender.Male);
        var target = User.Create("Target", "User", "05551110005", "target@example.com", new DateOnly(1992, 1, 1), Gender.Female);
        await db.Users.AddRangeAsync(admin, target);
        await db.SaveChangesAsync();

        var roleHandler = new UpdateUserRoleCommandHandler(db);
        await roleHandler.Handle(new UpdateUserRoleCommand(target.Id, UserRole.Organizer), CancellationToken.None);
        Assert.That(target.Role, Is.EqualTo(UserRole.Organizer));

        var reportHandler = new ReportUserCommandHandler(db);
        var reportId = await reportHandler.Handle(
            new ReportUserCommand(admin.Id, target.Id, "Spam", "Tekrarlayan mesajlar"),
            CancellationToken.None);

        var reviewHandler = new ReviewUserReportCommandHandler(db);
        await reviewHandler.Handle(new ReviewUserReportCommand(reportId, admin.Id, ReportStatus.Resolved), CancellationToken.None);

        var report = await db.UserReports.FirstAsync(r => r.Id == reportId);
        Assert.That(report.Status, Is.EqualTo(ReportStatus.Resolved));
        Assert.That(report.ReviewedBy, Is.EqualTo(admin.Id));
    }
}
