using BuildingBlocks.Application.Messaging;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Modules.Chat.Application.Abstractions;
using Modules.Chat.Domain.Entities;
using Modules.Chat.Domain.Enums;

namespace Modules.Chat.Application.Features.IntegrationEvents;

public sealed class EventChatCreatedHandler : INotificationHandler<EventChatCreatedIntegrationEvent>
{
    private readonly IChatDbContext _context;
    private readonly IFirestoreChatSyncService _firestoreSync;

    public EventChatCreatedHandler(IChatDbContext context, IFirestoreChatSyncService firestoreSync)
    {
        _context = context;
        _firestoreSync = firestoreSync;
    }

    public async Task Handle(EventChatCreatedIntegrationEvent notification, CancellationToken cancellationToken)
    {
        var existing = await _context.ChatRooms
            .Include(r => r.Participants)
            .FirstOrDefaultAsync(r => r.EventId == notification.EventId, cancellationToken);

        if (existing is not null)
            return;

        var room = ChatRoom.CreateForEvent(notification.EventId, notification.OrganizerId, notification.Title);
        await _context.ChatRooms.AddAsync(room, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        await _firestoreSync.SyncEventChatRoomAsync(room, cancellationToken);
        foreach (var member in room.Participants)
        {
            await _firestoreSync.SyncMemberAsync(room, member, cancellationToken);
            await _firestoreSync.SyncInboxEntryAsync(room, member, cancellationToken);
        }
    }
}

public sealed class EventChatUpdatedHandler : INotificationHandler<EventChatUpdatedIntegrationEvent>
{
    private readonly IChatDbContext _context;
    private readonly IFirestoreChatSyncService _firestoreSync;

    public EventChatUpdatedHandler(IChatDbContext context, IFirestoreChatSyncService firestoreSync)
    {
        _context = context;
        _firestoreSync = firestoreSync;
    }

    public async Task Handle(EventChatUpdatedIntegrationEvent notification, CancellationToken cancellationToken)
    {
        var room = await _context.ChatRooms
            .Include(r => r.Participants)
            .FirstOrDefaultAsync(r => r.EventId == notification.EventId, cancellationToken);

        if (room is null)
            return;

        room.UpdateTitle(notification.Title);
        await _context.SaveChangesAsync(cancellationToken);

        await _firestoreSync.SyncEventChatRoomAsync(room, cancellationToken);
        foreach (var member in room.Participants.Where(p => p.Status == ChatParticipantStatus.Active))
        {
            await _firestoreSync.SyncInboxEntryAsync(room, member, cancellationToken);
        }
    }
}

public sealed class EventParticipantJoinedHandler : INotificationHandler<EventParticipantJoinedIntegrationEvent>
{
    private readonly IChatDbContext _context;
    private readonly IFirestoreChatSyncService _firestoreSync;

    public EventParticipantJoinedHandler(IChatDbContext context, IFirestoreChatSyncService firestoreSync)
    {
        _context = context;
        _firestoreSync = firestoreSync;
    }

    public async Task Handle(EventParticipantJoinedIntegrationEvent notification, CancellationToken cancellationToken)
    {
        var room = await _context.ChatRooms
            .Include(r => r.Participants)
            .FirstOrDefaultAsync(r => r.EventId == notification.EventId, cancellationToken);

        if (room is null || room.State != ChatRoomState.Active)
            return;

        var participant = room.AddOrReactivateParticipant(notification.UserId);
        await _context.SaveChangesAsync(cancellationToken);

        await _firestoreSync.SyncMemberAsync(room, participant, cancellationToken);
        await _firestoreSync.SyncInboxEntryAsync(room, participant, cancellationToken);
    }
}

public sealed class EventParticipantLeftHandler : INotificationHandler<EventParticipantLeftIntegrationEvent>
{
    private readonly IChatDbContext _context;
    private readonly IFirestoreChatSyncService _firestoreSync;

    public EventParticipantLeftHandler(IChatDbContext context, IFirestoreChatSyncService firestoreSync)
    {
        _context = context;
        _firestoreSync = firestoreSync;
    }

    public async Task Handle(EventParticipantLeftIntegrationEvent notification, CancellationToken cancellationToken)
    {
        var room = await _context.ChatRooms
            .Include(r => r.Participants)
            .FirstOrDefaultAsync(r => r.EventId == notification.EventId, cancellationToken);

        if (room is null)
            return;

        var participant = room.RemoveParticipant(notification.UserId);
        if (participant is null)
            return;

        await _context.SaveChangesAsync(cancellationToken);

        await _firestoreSync.SyncMemberAsync(room, participant, cancellationToken);
        await _firestoreSync.DeleteInboxEntryAsync(room, notification.UserId, cancellationToken);
    }
}

public sealed class EventCancelledHandler : INotificationHandler<EventCancelledIntegrationEvent>
{
    private readonly IChatDbContext _context;
    private readonly IFirestoreChatSyncService _firestoreSync;

    public EventCancelledHandler(IChatDbContext context, IFirestoreChatSyncService firestoreSync)
    {
        _context = context;
        _firestoreSync = firestoreSync;
    }

    public async Task Handle(EventCancelledIntegrationEvent notification, CancellationToken cancellationToken)
    {
        var room = await _context.ChatRooms
            .Include(r => r.Participants)
            .FirstOrDefaultAsync(r => r.EventId == notification.EventId, cancellationToken);

        if (room is null)
            return;

        room.Cancel();
        await _context.SaveChangesAsync(cancellationToken);

        await _firestoreSync.SyncEventChatRoomAsync(room, cancellationToken);
        foreach (var member in room.Participants.Where(p => p.Status == ChatParticipantStatus.Active))
        {
            await _firestoreSync.SyncInboxEntryAsync(room, member, cancellationToken);
        }
    }
}
