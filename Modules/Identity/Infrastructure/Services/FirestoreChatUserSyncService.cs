using BuildingBlocks.Infrastructure.Firebase;
using Microsoft.Extensions.Logging;
using Modules.Identity.Application.Abstractions;
using Modules.Identity.Domain.Entities;

namespace Modules.Identity.Infrastructure.Services;

public sealed class FirestoreChatUserSyncService : IFirestoreChatUserSyncService
{
    private readonly IFirestoreRestClient _firestore;
    private readonly ILogger<FirestoreChatUserSyncService> _logger;

    public FirestoreChatUserSyncService(
        IFirestoreRestClient firestore,
        ILogger<FirestoreChatUserSyncService> logger)
    {
        _firestore = firestore;
        _logger = logger;
    }

    public async Task SyncUserStatusAsync(User user, bool isActive, CancellationToken cancellationToken = default)
    {
        try
        {
            var env = _firestore.CurrentEnvironment;
            var uid = _firestore.FormatUid(user.Id);
            var path = $"environments/{env}/chatUsers/{Uri.EscapeDataString(uid)}";

            var fields = new Dictionary<string, object?>
            {
                ["status"] = isActive ? "active" : "suspended",
                ["displayName"] = user.FullName,
                ["updatedAt"] = DateTime.UtcNow
            };

            await _firestore.PatchDocumentAsync(path, fields, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Firestore chatUsers senkronizasyonu sırasında hata oluştu. UserId: {UserId}", user.Id);
        }
    }
}
