using BuildingBlocks.Application.Abstractions;
using BuildingBlocks.Domain.Exceptions;
using BuildingBlocks.Infrastructure.Firebase;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Modules.Chat.Application.Abstractions;
using Modules.Chat.Application.DTOs;
using Modules.Chat.Domain.Enums;

namespace Modules.Chat.Application.Features.Rooms;

public record GetMyChatRoomsQuery(Guid UserId) : IQuery<List<ChatRoomDto>>;

public class GetMyChatRoomsQueryValidator : AbstractValidator<GetMyChatRoomsQuery>
{
    public GetMyChatRoomsQueryValidator()
    {
        RuleFor(x => x.UserId).NotEmpty().WithMessage("Kullanıcı kimliği zorunludur.");
    }
}

public class GetMyChatRoomsQueryHandler : IQueryHandler<GetMyChatRoomsQuery, List<ChatRoomDto>>
{
    private readonly IChatDbContext _context;

    public GetMyChatRoomsQueryHandler(IChatDbContext context)
    {
        _context = context;
    }

    public async Task<List<ChatRoomDto>> Handle(GetMyChatRoomsQuery request, CancellationToken cancellationToken)
    {
        var rooms = await _context.ChatRooms
            .AsNoTracking()
            .Include(r => r.Participants)
            .Where(r => r.Participants.Any(p => p.UserId == request.UserId && p.Status == ChatParticipantStatus.Active))
            .OrderByDescending(r => r.UpdatedAt ?? r.CreatedAt)
            .ToListAsync(cancellationToken);

        return rooms.Select(r =>
        {
            var me = r.Participants.First(p => p.UserId == request.UserId && p.Status == ChatParticipantStatus.Active);
            var activeCount = r.Participants.Count(p => p.Status == ChatParticipantStatus.Active);

            return new ChatRoomDto(
                r.Id,
                r.EventId,
                r.FirestoreChatId,
                r.Title,
                r.OrganizerId,
                r.State,
                me.CanSend,
                me.MutedUntil,
                activeCount,
                r.CreatedAt);
        }).ToList();
    }
}

public record GetEventChatRoomQuery(Guid EventId, Guid UserId) : IQuery<EventChatDetailDto>;

public class GetEventChatRoomQueryValidator : AbstractValidator<GetEventChatRoomQuery>
{
    public GetEventChatRoomQueryValidator()
    {
        RuleFor(x => x.EventId).NotEmpty().WithMessage("Etkinlik kimliği zorunludur.");
        RuleFor(x => x.UserId).NotEmpty().WithMessage("Kullanıcı kimliği zorunludur.");
    }
}

public class GetEventChatRoomQueryHandler : IQueryHandler<GetEventChatRoomQuery, EventChatDetailDto>
{
    private readonly IChatDbContext _context;
    private readonly IFirestoreRestClient _firestore;

    public GetEventChatRoomQueryHandler(IChatDbContext context, IFirestoreRestClient firestore)
    {
        _context = context;
        _firestore = firestore;
    }

    public async Task<EventChatDetailDto> Handle(GetEventChatRoomQuery request, CancellationToken cancellationToken)
    {
        var room = await _context.ChatRooms
            .AsNoTracking()
            .Include(r => r.Participants)
            .FirstOrDefaultAsync(r => r.EventId == request.EventId, cancellationToken);

        if (room is null)
            throw new NotFoundException("Bu etkinlik için sohbet odası bulunamadı.");

        var me = room.Participants.FirstOrDefault(p => p.UserId == request.UserId && p.Status == ChatParticipantStatus.Active);
        if (me is null)
            throw new UnauthorizedAccessException("Bu etkinlik sohbet odasına erişim yetkiniz yok.");

        var activeMembers = room.Participants
            .Where(p => p.Status == ChatParticipantStatus.Active)
            .Select(p => new ChatParticipantDto(p.UserId, p.Role, p.Status, p.CanSend, p.MutedUntil, p.JoinedAt))
            .ToList();

        var firestorePath = $"environments/{_firestore.CurrentEnvironment}/eventChats/{room.FirestoreChatId}";

        return new EventChatDetailDto(
            room.Id,
            room.EventId,
            room.FirestoreChatId,
            firestorePath,
            room.Title,
            room.OrganizerId,
            room.State,
            me.CanSend,
            me.MutedUntil,
            activeMembers);
    }
}

public record MuteChatParticipantCommand(
    Guid EventId,
    Guid RequesterId,
    bool IsModeratorOrAdmin,
    Guid TargetUserId,
    bool CanSend,
    int? DurationMinutes = null
) : ICommand<ChatParticipantDto>;

public class MuteChatParticipantCommandValidator : AbstractValidator<MuteChatParticipantCommand>
{
    public MuteChatParticipantCommandValidator()
    {
        RuleFor(x => x.EventId).NotEmpty().WithMessage("Etkinlik kimliği zorunludur.");
        RuleFor(x => x.RequesterId).NotEmpty().WithMessage("Yetkili kullanıcı kimliği zorunludur.");
        RuleFor(x => x.TargetUserId).NotEmpty().WithMessage("Hedef kullanıcı kimliği zorunludur.");
        RuleFor(x => x.DurationMinutes)
            .GreaterThan(0).When(x => !x.CanSend && x.DurationMinutes.HasValue)
            .WithMessage("Susturma süresi en az 1 dakika olmalıdır.");
    }
}

public class MuteChatParticipantCommandHandler : ICommandHandler<MuteChatParticipantCommand, ChatParticipantDto>
{
    private readonly IChatDbContext _context;
    private readonly IFirestoreChatSyncService _firestoreSync;

    public MuteChatParticipantCommandHandler(
        IChatDbContext context,
        IFirestoreChatSyncService firestoreSync)
    {
        _context = context;
        _firestoreSync = firestoreSync;
    }

    public async Task<ChatParticipantDto> Handle(MuteChatParticipantCommand request, CancellationToken cancellationToken)
    {
        var room = await _context.ChatRooms
            .Include(r => r.Participants)
            .FirstOrDefaultAsync(r => r.EventId == request.EventId, cancellationToken);

        if (room is null)
            throw new NotFoundException("Etkinlik sohbet odası bulunamadı.");

        if (room.OrganizerId != request.RequesterId && !request.IsModeratorOrAdmin)
            throw new UnauthorizedAccessException("Yalnızca etkinlik organizatörü veya moderatör üye susturabilir.");

        DateTime? mutedUntil = !request.CanSend && request.DurationMinutes.HasValue
            ? DateTime.UtcNow.AddMinutes(request.DurationMinutes.Value)
            : null;

        var participant = room.SetParticipantMute(request.TargetUserId, request.CanSend, mutedUntil);
        await _context.SaveChangesAsync(cancellationToken);

        await _firestoreSync.SyncMemberAsync(room, participant, cancellationToken);

        return new ChatParticipantDto(
            participant.UserId,
            participant.Role,
            participant.Status,
            participant.CanSend,
            participant.MutedUntil,
            participant.JoinedAt);
    }
}
