using MediatR;

namespace BuildingBlocks.Application.Messaging;

public record EventChatCreatedIntegrationEvent(
    Guid EventId,
    Guid OrganizerId,
    string Title
) : INotification;

public record EventChatUpdatedIntegrationEvent(
    Guid EventId,
    string Title
) : INotification;

public record EventParticipantJoinedIntegrationEvent(
    Guid EventId,
    Guid UserId
) : INotification;

public record EventParticipantLeftIntegrationEvent(
    Guid EventId,
    Guid UserId
) : INotification;

public record EventCancelledIntegrationEvent(
    Guid EventId,
    string Reason
) : INotification;
