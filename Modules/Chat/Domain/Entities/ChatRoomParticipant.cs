using BuildingBlocks.Domain;
using Modules.Chat.Domain.Enums;

namespace Modules.Chat.Domain.Entities;

public class ChatRoomParticipant : Entity<Guid>
{
    public Guid ChatRoomId { get; private set; }
    public Guid UserId { get; private set; }
    public ChatParticipantRole Role { get; private set; } = ChatParticipantRole.Member;
    public ChatParticipantStatus Status { get; private set; } = ChatParticipantStatus.Active;
    public bool CanSend { get; private set; } = true;
    public DateTime? MutedUntil { get; private set; }
    public DateTime JoinedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private ChatRoomParticipant() { }

    public ChatRoomParticipant(Guid chatRoomId, Guid userId, ChatParticipantRole role)
    {
        Id = Guid.NewGuid();
        ChatRoomId = chatRoomId;
        UserId = userId;
        Role = role;
        Status = ChatParticipantStatus.Active;
        CanSend = true;
        JoinedAt = DateTime.UtcNow;
    }

    public void Reactivate(ChatParticipantRole role)
    {
        Role = role;
        Status = ChatParticipantStatus.Active;
        CanSend = true;
        MutedUntil = null;
        UpdatedAt = DateTime.UtcNow;
    }

    public void MarkRemoved()
    {
        Status = ChatParticipantStatus.Removed;
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetMute(bool canSend, DateTime? mutedUntil)
    {
        CanSend = canSend;
        MutedUntil = canSend ? null : mutedUntil;
        UpdatedAt = DateTime.UtcNow;
    }
}
