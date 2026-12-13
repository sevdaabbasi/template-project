using BuildingBlocks.Domain;

namespace Modules.Events.Domain.Entities;

public class EventParticipant : Entity<Guid>
{
    public Guid EventId { get; private set; }
    public Guid UserId { get; private set; }
    public DateTime JoinedAt { get; private set; }
    public DateTime? CheckedInAt { get; private set; }
    public double? CheckInLatitude { get; private set; }
    public double? CheckInLongitude { get; private set; }

    private EventParticipant() { }

    public EventParticipant(Guid eventId, Guid userId)
    {
        Id = Guid.NewGuid();
        EventId = eventId;
        UserId = userId;
        JoinedAt = DateTime.UtcNow;
    }

    public void MarkCheckedIn(double? latitude = null, double? longitude = null)
    {
        if (CheckedInAt.HasValue)
            throw new InvalidOperationException("Bu etkinlik için zaten check-in yaptınız.");

        CheckedInAt = DateTime.UtcNow;
        CheckInLatitude = latitude;
        CheckInLongitude = longitude;
    }
}
