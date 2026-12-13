using BuildingBlocks.Application.Abstractions;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Exceptions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Modules.Events.Application.Abstractions;
using Modules.Events.Application.Common;
using Modules.Events.Application.DTOs;

namespace Modules.Events.Application.Features.Events;

public record JoinEventCommand(Guid EventId, Guid UserId) : ICommand<EventDto>;

public class JoinEventCommandValidator : AbstractValidator<JoinEventCommand>
{
    public JoinEventCommandValidator()
    {
        RuleFor(x => x.EventId)
            .NotEmpty().WithMessage("Etkinlik kimliği zorunludur.");

        RuleFor(x => x.UserId)
            .NotEmpty().WithMessage("Kullanıcı kimliği zorunludur.");
    }
}

public class JoinEventCommandHandler : ICommandHandler<JoinEventCommand, EventDto>
{
    private readonly IEventsDbContext _context;
    private readonly IEventDispatcher? _eventDispatcher;

    public JoinEventCommandHandler(IEventsDbContext context, IEventDispatcher? eventDispatcher = null)
    {
        _context = context;
        _eventDispatcher = eventDispatcher;
    }

    public async Task<EventDto> Handle(JoinEventCommand request, CancellationToken cancellationToken)
    {
        var ev = await _context.Events
            .Include(e => e.Rules)
            .Include(e => e.Participants)
            .Include(e => e.WaitlistEntries)
            .FirstOrDefaultAsync(e => e.Id == request.EventId, cancellationToken);

        if (ev == null)
            throw new NotFoundException("Etkinlik bulunamadı.");

        ev.AddParticipant(request.UserId);
        await _context.SaveChangesAsync(cancellationToken);

        if (_eventDispatcher is not null)
        {
            await _eventDispatcher.PublishAsync(
                new EventParticipantJoinedIntegrationEvent(ev.Id, request.UserId),
                cancellationToken);
        }

        return EventMapper.ToDto(ev, request.UserId);
    }
}

public record LeaveEventCommand(Guid EventId, Guid UserId) : ICommand;

public class LeaveEventCommandValidator : AbstractValidator<LeaveEventCommand>
{
    public LeaveEventCommandValidator()
    {
        RuleFor(x => x.EventId)
            .NotEmpty().WithMessage("Etkinlik kimliği zorunludur.");

        RuleFor(x => x.UserId)
            .NotEmpty().WithMessage("Kullanıcı kimliği zorunludur.");
    }
}

public class LeaveEventCommandHandler : ICommandHandler<LeaveEventCommand>
{
    private readonly IEventsDbContext _context;
    private readonly IEventDispatcher? _eventDispatcher;

    public LeaveEventCommandHandler(IEventsDbContext context, IEventDispatcher? eventDispatcher = null)
    {
        _context = context;
        _eventDispatcher = eventDispatcher;
    }

    public async Task Handle(LeaveEventCommand request, CancellationToken cancellationToken)
    {
        var ev = await _context.Events
            .Include(e => e.Participants)
            .Include(e => e.WaitlistEntries)
            .FirstOrDefaultAsync(e => e.Id == request.EventId, cancellationToken);

        if (ev == null)
            throw new NotFoundException("Etkinlik bulunamadı.");

        var promotedUserId = ev.RemoveParticipantAndPromoteNext(request.UserId);
        await _context.SaveChangesAsync(cancellationToken);

        if (_eventDispatcher is not null)
        {
            await _eventDispatcher.PublishAsync(
                new EventParticipantLeftIntegrationEvent(ev.Id, request.UserId),
                cancellationToken);

            if (promotedUserId.HasValue)
            {
                await _eventDispatcher.PublishAsync(
                    new EventParticipantJoinedIntegrationEvent(ev.Id, promotedUserId.Value),
                    cancellationToken);
            }
        }
    }
}

public record ParticipantDto(
    Guid UserId,
    DateTime JoinedAt
);

public record GetEventParticipantsQuery(Guid EventId) : IQuery<List<ParticipantDto>>;

public class GetEventParticipantsQueryValidator : AbstractValidator<GetEventParticipantsQuery>
{
    public GetEventParticipantsQueryValidator()
    {
        RuleFor(x => x.EventId)
            .NotEmpty().WithMessage("Etkinlik kimliği zorunludur.");
    }
}

public class GetEventParticipantsQueryHandler : IQueryHandler<GetEventParticipantsQuery, List<ParticipantDto>>
{
    private readonly IEventsDbContext _context;

    public GetEventParticipantsQueryHandler(IEventsDbContext context)
    {
        _context = context;
    }

    public async Task<List<ParticipantDto>> Handle(GetEventParticipantsQuery request, CancellationToken cancellationToken)
    {
        var participants = await _context.EventParticipants
            .Where(p => p.EventId == request.EventId)
            .OrderBy(p => p.JoinedAt)
            .Select(p => new ParticipantDto(p.UserId, p.JoinedAt))
            .ToListAsync(cancellationToken);

        return participants;
    }
}
