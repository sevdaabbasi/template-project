using BuildingBlocks.Infrastructure.Firebase;
using FluentValidation.TestHelper;
using Microsoft.EntityFrameworkCore;
using Modules.Chat.Application.Abstractions;
using Modules.Chat.Application.Features.IntegrationEvents;
using Modules.Chat.Application.Features.Rooms;
using Modules.Chat.Domain.Entities;
using Modules.Chat.Domain.Enums;
using Modules.Chat.Infrastructure.Persistence;
using NUnit.Framework;

namespace Modules.Chat.Tests;

[TestFixture]
public class ChatRoomTests
{
    private sealed class FakeFirestoreChatSyncService : IFirestoreChatSyncService
    {
        public int RoomSyncCount { get; private set; }
        public int MemberSyncCount { get; private set; }
        public int InboxSyncCount { get; private set; }
        public int InboxDeleteCount { get; private set; }

        public Task SyncEventChatRoomAsync(ChatRoom room, CancellationToken cancellationToken = default)
        {
            RoomSyncCount++;
            return Task.CompletedTask;
        }

        public Task SyncMemberAsync(ChatRoom room, ChatRoomParticipant participant, CancellationToken cancellationToken = default)
        {
            MemberSyncCount++;
            return Task.CompletedTask;
        }

        public Task SyncInboxEntryAsync(ChatRoom room, ChatRoomParticipant participant, CancellationToken cancellationToken = default)
        {
            InboxSyncCount++;
            return Task.CompletedTask;
        }

        public Task DeleteInboxEntryAsync(ChatRoom room, Guid userId, CancellationToken cancellationToken = default)
        {
            InboxDeleteCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeFirestoreRestClient : IFirestoreRestClient
    {
        public string CurrentEnvironment => "development";
        public string FormatUid(Guid userId) => $"dev_{userId:D}";
        public Task PatchDocumentAsync(string relativeDocumentPath, IDictionary<string, object?> fields, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task DeleteDocumentAsync(string relativeDocumentPath, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private static ChatDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<ChatDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ChatDbContext(options);
    }

    [Test]
    public async Task IntegrationEvents_CreateJoinLeaveCancel_SyncRoomAndParticipants()
    {
        await using var db = CreateDbContext();
        var sync = new FakeFirestoreChatSyncService();
        var eventId = Guid.NewGuid();
        var organizerId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        await new EventChatCreatedHandler(db, sync).Handle(
            new BuildingBlocks.Application.Messaging.EventChatCreatedIntegrationEvent(eventId, organizerId, "Kamp Grubu"),
            CancellationToken.None);

        await new EventParticipantJoinedHandler(db, sync).Handle(
            new BuildingBlocks.Application.Messaging.EventParticipantJoinedIntegrationEvent(eventId, userId),
            CancellationToken.None);

        var room = await db.ChatRooms.Include(r => r.Participants).FirstAsync(r => r.EventId == eventId);
        Assert.That(room.FirestoreChatId, Is.EqualTo(eventId.ToString("D")));
        Assert.That(room.Participants.Count(p => p.Status == ChatParticipantStatus.Active), Is.EqualTo(2));

        await new EventParticipantLeftHandler(db, sync).Handle(
            new BuildingBlocks.Application.Messaging.EventParticipantLeftIntegrationEvent(eventId, userId),
            CancellationToken.None);

        room = await db.ChatRooms.Include(r => r.Participants).FirstAsync(r => r.EventId == eventId);
        Assert.That(room.Participants.Count(p => p.Status == ChatParticipantStatus.Active), Is.EqualTo(1));
        Assert.That(sync.InboxDeleteCount, Is.EqualTo(1));

        await new EventCancelledHandler(db, sync).Handle(
            new BuildingBlocks.Application.Messaging.EventCancelledIntegrationEvent(eventId, "Yağmur"),
            CancellationToken.None);

        room = await db.ChatRooms.FirstAsync(r => r.EventId == eventId);
        Assert.That(room.State, Is.EqualTo(ChatRoomState.Cancelled));
    }

    [Test]
    public async Task MuteParticipant_OrganizerMutesMember_UpdatesCanSendAndMutedUntil()
    {
        await using var db = CreateDbContext();
        var sync = new FakeFirestoreChatSyncService();
        var eventId = Guid.NewGuid();
        var organizerId = Guid.NewGuid();
        var memberId = Guid.NewGuid();

        var room = ChatRoom.CreateForEvent(eventId, organizerId, "Doğa Yürüyüşü");
        room.AddOrReactivateParticipant(memberId);
        await db.ChatRooms.AddAsync(room);
        await db.SaveChangesAsync();

        var handler = new MuteChatParticipantCommandHandler(db, sync);
        var result = await handler.Handle(
            new MuteChatParticipantCommand(eventId, organizerId, false, memberId, false, 60),
            CancellationToken.None);

        Assert.That(result.CanSend, Is.False);
        Assert.That(result.MutedUntil, Is.Not.Null);
        Assert.That(sync.MemberSyncCount, Is.EqualTo(1));

        Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.Handle(new MuteChatParticipantCommand(eventId, organizerId, false, organizerId, false, 30), CancellationToken.None));
    }

    [Test]
    public async Task GetEventChatRoom_NonMember_ThrowsUnauthorized()
    {
        await using var db = CreateDbContext();
        var eventId = Guid.NewGuid();
        var organizerId = Guid.NewGuid();
        var strangerId = Guid.NewGuid();

        var room = ChatRoom.CreateForEvent(eventId, organizerId, "Test Odası");
        await db.ChatRooms.AddAsync(room);
        await db.SaveChangesAsync();

        var handler = new GetEventChatRoomQueryHandler(db, new FakeFirestoreRestClient());

        Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            handler.Handle(new GetEventChatRoomQuery(eventId, strangerId), CancellationToken.None));

        var detail = await handler.Handle(new GetEventChatRoomQuery(eventId, organizerId), CancellationToken.None);
        Assert.That(detail.FirestoreCollectionPath, Is.EqualTo($"environments/development/eventChats/{eventId:D}"));
    }

    [Test]
    public void Validators_InvalidMuteDuration_HasValidationError()
    {
        var validator = new MuteChatParticipantCommandValidator();
        var result = validator.TestValidate(
            new MuteChatParticipantCommand(Guid.NewGuid(), Guid.NewGuid(), false, Guid.NewGuid(), false, 0));
        result.ShouldHaveValidationErrorFor(x => x.DurationMinutes);
    }
}
