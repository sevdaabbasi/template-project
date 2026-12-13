using BuildingBlocks.Domain;
using Modules.Chat.Domain.Enums;

namespace Modules.Chat.Domain.Entities;

public class ChatRoom : AggregateRoot<Guid>
{
    public Guid EventId { get; private set; }
    public string FirestoreChatId { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public Guid OrganizerId { get; private set; }
    public ChatRoomType Type { get; private set; } = ChatRoomType.EventGroup;
    public ChatRoomState State { get; private set; } = ChatRoomState.Active;
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private readonly List<ChatRoomParticipant> _participants = new();
    public IReadOnlyCollection<ChatRoomParticipant> Participants => _participants.AsReadOnly();

    private ChatRoom() { }

    public static ChatRoom CreateForEvent(Guid eventId, Guid organizerId, string title)
    {
        var room = new ChatRoom
        {
            Id = Guid.NewGuid(),
            EventId = eventId,
            FirestoreChatId = eventId.ToString("D"),
            Title = title.Trim(),
            OrganizerId = organizerId,
            Type = ChatRoomType.EventGroup,
            State = ChatRoomState.Active,
            CreatedAt = DateTime.UtcNow
        };

        room._participants.Add(new ChatRoomParticipant(room.Id, organizerId, ChatParticipantRole.Organizer));
        return room;
    }

    public ChatRoomParticipant AddOrReactivateParticipant(Guid userId, ChatParticipantRole role = ChatParticipantRole.Member)
    {
        if (State != ChatRoomState.Active)
            throw new InvalidOperationException("Yalnızca aktif sohbet odalarına katılımcı eklenebilir.");

        var existing = _participants.FirstOrDefault(p => p.UserId == userId);
        if (existing is not null)
        {
            existing.Reactivate(existing.Role == ChatParticipantRole.Organizer ? ChatParticipantRole.Organizer : role);
            UpdatedAt = DateTime.UtcNow;
            return existing;
        }

        var participant = new ChatRoomParticipant(Id, userId, role);
        _participants.Add(participant);
        UpdatedAt = DateTime.UtcNow;
        return participant;
    }

    public ChatRoomParticipant? RemoveParticipant(Guid userId)
    {
        var participant = _participants.FirstOrDefault(p => p.UserId == userId && p.Status == ChatParticipantStatus.Active);
        if (participant is null)
            return null;

        participant.MarkRemoved();
        UpdatedAt = DateTime.UtcNow;
        return participant;
    }

    public ChatRoomParticipant SetParticipantMute(Guid targetUserId, bool canSend, DateTime? mutedUntil)
    {
        if (State != ChatRoomState.Active)
            throw new InvalidOperationException("Kapalı sohbet odasında susturma işlemi yapılamaz.");

        if (targetUserId == OrganizerId)
            throw new InvalidOperationException("Etkinlik organizatörü sohbet odasında susturulamaz.");

        var participant = _participants.FirstOrDefault(p => p.UserId == targetUserId && p.Status == ChatParticipantStatus.Active);
        if (participant is null)
            throw new InvalidOperationException("Kullanıcı bu sohbet odasının aktif bir üyesi değil.");

        participant.SetMute(canSend, mutedUntil);
        UpdatedAt = DateTime.UtcNow;
        return participant;
    }

    public void UpdateTitle(string title)
    {
        Title = title.Trim();
        UpdatedAt = DateTime.UtcNow;
    }

    public void Cancel()
    {
        State = ChatRoomState.Cancelled;
        UpdatedAt = DateTime.UtcNow;
    }
}
