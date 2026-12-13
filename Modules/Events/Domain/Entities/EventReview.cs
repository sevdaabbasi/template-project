using BuildingBlocks.Domain;

namespace Modules.Events.Domain.Entities;

public class EventReview : Entity<Guid>
{
    public Guid EventId { get; private set; }
    public Guid UserId { get; private set; }
    public int Rating { get; private set; }
    public string? Comment { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private EventReview() { }

    public EventReview(Guid eventId, Guid userId, int rating, string? comment = null)
    {
        Id = Guid.NewGuid();
        EventId = eventId;
        UserId = userId;
        Rating = rating;
        Comment = comment?.Trim();
        CreatedAt = DateTime.UtcNow;
    }
}
