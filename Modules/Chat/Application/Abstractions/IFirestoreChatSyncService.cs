using Modules.Chat.Domain.Entities;

namespace Modules.Chat.Application.Abstractions;

public interface IFirestoreChatSyncService
{
    Task SyncEventChatRoomAsync(ChatRoom room, CancellationToken cancellationToken = default);
    Task SyncMemberAsync(ChatRoom room, ChatRoomParticipant participant, CancellationToken cancellationToken = default);
    Task SyncInboxEntryAsync(ChatRoom room, ChatRoomParticipant participant, CancellationToken cancellationToken = default);
    Task DeleteInboxEntryAsync(ChatRoom room, Guid userId, CancellationToken cancellationToken = default);
}
