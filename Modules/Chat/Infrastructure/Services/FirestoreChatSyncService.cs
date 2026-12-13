using BuildingBlocks.Infrastructure.Firebase;
using Microsoft.Extensions.Logging;
using Modules.Chat.Application.Abstractions;
using Modules.Chat.Domain.Entities;
using Modules.Chat.Domain.Enums;

namespace Modules.Chat.Infrastructure.Services;

public sealed class FirestoreChatSyncService : IFirestoreChatSyncService
{
    private readonly IFirestoreRestClient _firestore;
    private readonly ILogger<FirestoreChatSyncService> _logger;

    public FirestoreChatSyncService(
        IFirestoreRestClient firestore,
        ILogger<FirestoreChatSyncService> logger)
    {
        _firestore = firestore;
        _logger = logger;
    }

    public async Task SyncEventChatRoomAsync(ChatRoom room, CancellationToken cancellationToken = default)
    {
        try
        {
            var env = _firestore.CurrentEnvironment;
            var path = $"environments/{env}/eventChats/{Uri.EscapeDataString(room.FirestoreChatId)}";
            var fields = new Dictionary<string, object?>
            {
                ["eventId"] = room.EventId.ToString("D"),
                ["title"] = room.Title,
                ["organizerId"] = _firestore.FormatUid(room.OrganizerId),
                ["state"] = MapRoomState(room.State),
                ["updatedAt"] = DateTime.UtcNow
            };

            await _firestore.PatchDocumentAsync(path, fields, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Firestore eventChat senkronizasyonu başarısız. EventId: {EventId}", room.EventId);
        }
    }

    public async Task SyncMemberAsync(ChatRoom room, ChatRoomParticipant participant, CancellationToken cancellationToken = default)
    {
        try
        {
            var env = _firestore.CurrentEnvironment;
            var uid = _firestore.FormatUid(participant.UserId);
            var path = $"environments/{env}/eventChats/{Uri.EscapeDataString(room.FirestoreChatId)}/members/{Uri.EscapeDataString(uid)}";

            var fields = new Dictionary<string, object?>
            {
                ["status"] = participant.Status == ChatParticipantStatus.Active ? "active" : "removed",
                ["role"] = participant.Role == ChatParticipantRole.Organizer ? "organizer" : "member",
                ["canSend"] = participant.CanSend,
                ["mutedUntil"] = participant.MutedUntil,
                ["joinedAt"] = participant.JoinedAt,
                ["updatedAt"] = DateTime.UtcNow
            };

            await _firestore.PatchDocumentAsync(path, fields, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Firestore eventChat üye senkronizasyonu başarısız. EventId: {EventId}, UserId: {UserId}",
                room.EventId,
                participant.UserId);
        }
    }

    public async Task SyncInboxEntryAsync(ChatRoom room, ChatRoomParticipant participant, CancellationToken cancellationToken = default)
    {
        try
        {
            var env = _firestore.CurrentEnvironment;
            var uid = _firestore.FormatUid(participant.UserId);
            var entryId = $"event_{room.FirestoreChatId}";
            var path = $"environments/{env}/chatUsers/{Uri.EscapeDataString(uid)}/inbox/{Uri.EscapeDataString(entryId)}";

            var fields = new Dictionary<string, object?>
            {
                ["roomId"] = room.FirestoreChatId,
                ["channel"] = "eventChats",
                ["eventId"] = room.EventId.ToString("D"),
                ["title"] = room.Title,
                ["state"] = MapRoomState(room.State),
                ["memberStatus"] = participant.Status == ChatParticipantStatus.Active ? "active" : "removed",
                ["updatedAt"] = DateTime.UtcNow
            };

            await _firestore.PatchDocumentAsync(path, fields, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Firestore inbox senkronizasyonu başarısız. EventId: {EventId}, UserId: {UserId}",
                room.EventId,
                participant.UserId);
        }
    }

    public async Task DeleteInboxEntryAsync(ChatRoom room, Guid userId, CancellationToken cancellationToken = default)
    {
        try
        {
            var env = _firestore.CurrentEnvironment;
            var uid = _firestore.FormatUid(userId);
            var entryId = $"event_{room.FirestoreChatId}";
            var path = $"environments/{env}/chatUsers/{Uri.EscapeDataString(uid)}/inbox/{Uri.EscapeDataString(entryId)}";

            await _firestore.DeleteDocumentAsync(path, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Firestore inbox silme işlemi başarısız. EventId: {EventId}, UserId: {UserId}",
                room.EventId,
                userId);
        }
    }

    private static string MapRoomState(ChatRoomState state) => state switch
    {
        ChatRoomState.Active => "active",
        ChatRoomState.Cancelled => "cancelled",
        _ => "closed"
    };
}
