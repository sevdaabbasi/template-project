using Modules.Events.Application.DTOs;
using Modules.Events.Domain.Entities;

namespace Modules.Events.Application.Common;

public static class EventMapper
{
    public static EventDto ToDto(Event ev, Guid? currentUserId = null)
    {
        var isJoined = currentUserId.HasValue && ev.Participants.Any(p => p.UserId == currentUserId.Value);

        return new EventDto(
            ev.Id,
            ev.OrganizerId,
            ev.Title,
            ev.EventDate,
            ev.LocationUrl,
            ev.LocationName,
            ev.CityId,
            ev.InterestId,
            ev.Capacity,
            ev.IsPaid,
            ev.Price,
            ev.GroupChatUrl,
            ev.ExtraNotes,
            ev.Status,
            ev.Rules.OrderBy(r => r.DisplayOrder)
                .Select(r => new EventRuleDto(r.Id, r.RuleText, r.IsCustom, r.DisplayOrder))
                .ToList(),
            ev.GenerateWhatsAppAnnouncement(),
            ev.Participants.Count,
            isJoined,
            ev.CreatedAt
        );
    }
}
