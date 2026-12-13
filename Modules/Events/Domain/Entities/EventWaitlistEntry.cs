using BuildingBlocks.Domain;

namespace Modules.Events.Domain.Entities;

public class EventWaitlistEntry : Entity<Guid>
{
    public Guid EventId { get; private set; }
    public Guid UserId { get; private set; }
    public DateTime JoinedAt { get; private set; }

    private EventWaitlistEntry() { }

    public EventWaitlistEntry(Guid eventId, Guid userId)
    {
        Id = Guid.NewGuid();
        EventId = eventId;
        UserId = userId;
        JoinedAt = DateTime.UtcNow;
    }
}
