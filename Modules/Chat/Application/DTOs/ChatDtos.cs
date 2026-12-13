using Modules.Chat.Domain.Enums;

namespace Modules.Chat.Application.DTOs;

public record ChatRoomDto(
    Guid Id,
    Guid EventId,
    string FirestoreChatId,
    string Title,
    Guid OrganizerId,
    ChatRoomState State,
    bool CanSend,
    DateTime? MutedUntil,
    int ActiveMembersCount,
    DateTime CreatedAt
);

public record ChatParticipantDto(
    Guid UserId,
    ChatParticipantRole Role,
    ChatParticipantStatus Status,
    bool CanSend,
    DateTime? MutedUntil,
    DateTime JoinedAt
);

public record EventChatDetailDto(
    Guid Id,
    Guid EventId,
    string FirestoreChatId,
    string FirestoreCollectionPath,
    string Title,
    Guid OrganizerId,
    ChatRoomState State,
    bool CanSend,
    DateTime? MutedUntil,
    List<ChatParticipantDto> Members
);
