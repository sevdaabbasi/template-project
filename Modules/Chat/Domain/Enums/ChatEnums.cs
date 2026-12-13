namespace Modules.Chat.Domain.Enums;

public enum ChatRoomType
{
    EventGroup = 1
}

public enum ChatRoomState
{
    Active = 1,
    Cancelled = 2,
    Closed = 3
}

public enum ChatParticipantRole
{
    Member = 1,
    Organizer = 2
}

public enum ChatParticipantStatus
{
    Active = 1,
    Removed = 2
}
