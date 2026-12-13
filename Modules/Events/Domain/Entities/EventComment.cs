using BuildingBlocks.Domain;

namespace Modules.Events.Domain.Entities;

public class EventComment : Entity<Guid>
{
    public Guid EventId { get; private set; }
    public Guid UserId { get; private set; }
    public Guid? ParentCommentId { get; private set; }
    public string Content { get; private set; } = string.Empty;
    public bool IsDeleted { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private EventComment() { }

    public EventComment(Guid eventId, Guid userId, string content, Guid? parentCommentId = null)
    {
        Id = Guid.NewGuid();
        EventId = eventId;
        UserId = userId;
        ParentCommentId = parentCommentId;
        Content = content.Trim();
        IsDeleted = false;
        CreatedAt = DateTime.UtcNow;
    }

    public void SoftDelete()
    {
        IsDeleted = true;
        UpdatedAt = DateTime.UtcNow;
    }
}
