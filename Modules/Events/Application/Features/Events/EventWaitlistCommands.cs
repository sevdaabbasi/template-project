using BuildingBlocks.Application.Abstractions;
using BuildingBlocks.Domain.Exceptions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Modules.Events.Application.Abstractions;
using Modules.Events.Application.DTOs;

namespace Modules.Events.Application.Features.Events;

public record JoinWaitlistCommand(Guid EventId, Guid UserId) : ICommand<WaitlistEntryDto>;

public class JoinWaitlistCommandValidator : AbstractValidator<JoinWaitlistCommand>
{
    public JoinWaitlistCommandValidator()
    {
        RuleFor(x => x.EventId).NotEmpty().WithMessage("Etkinlik kimliği zorunludur.");
        RuleFor(x => x.UserId).NotEmpty().WithMessage("Kullanıcı kimliği zorunludur.");
    }
}

public class JoinWaitlistCommandHandler : ICommandHandler<JoinWaitlistCommand, WaitlistEntryDto>
{
    private readonly IEventsDbContext _context;

    public JoinWaitlistCommandHandler(IEventsDbContext context)
    {
        _context = context;
    }

    public async Task<WaitlistEntryDto> Handle(JoinWaitlistCommand request, CancellationToken cancellationToken)
    {
        var ev = await _context.Events
            .Include(e => e.Participants)
            .Include(e => e.WaitlistEntries)
            .FirstOrDefaultAsync(e => e.Id == request.EventId, cancellationToken);

        if (ev is null)
            throw new NotFoundException("Etkinlik bulunamadı.");

        var entry = ev.AddToWaitlist(request.UserId);
        await _context.SaveChangesAsync(cancellationToken);

        return new WaitlistEntryDto(entry.UserId, entry.JoinedAt);
    }
}

public record LeaveWaitlistCommand(Guid EventId, Guid UserId) : ICommand;

public class LeaveWaitlistCommandValidator : AbstractValidator<LeaveWaitlistCommand>
{
    public LeaveWaitlistCommandValidator()
    {
        RuleFor(x => x.EventId).NotEmpty().WithMessage("Etkinlik kimliği zorunludur.");
        RuleFor(x => x.UserId).NotEmpty().WithMessage("Kullanıcı kimliği zorunludur.");
    }
}

public class LeaveWaitlistCommandHandler : ICommandHandler<LeaveWaitlistCommand>
{
    private readonly IEventsDbContext _context;

    public LeaveWaitlistCommandHandler(IEventsDbContext context)
    {
        _context = context;
    }

    public async Task Handle(LeaveWaitlistCommand request, CancellationToken cancellationToken)
    {
        var ev = await _context.Events
            .Include(e => e.WaitlistEntries)
            .FirstOrDefaultAsync(e => e.Id == request.EventId, cancellationToken);

        if (ev is null)
            throw new NotFoundException("Etkinlik bulunamadı.");

        ev.RemoveFromWaitlist(request.UserId);
        await _context.SaveChangesAsync(cancellationToken);
    }
}

public record GetEventWaitlistQuery(Guid EventId) : IQuery<List<WaitlistEntryDto>>;

public class GetEventWaitlistQueryValidator : AbstractValidator<GetEventWaitlistQuery>
{
    public GetEventWaitlistQueryValidator()
    {
        RuleFor(x => x.EventId).NotEmpty().WithMessage("Etkinlik kimliği zorunludur.");
    }
}

public class GetEventWaitlistQueryHandler : IQueryHandler<GetEventWaitlistQuery, List<WaitlistEntryDto>>
{
    private readonly IEventsDbContext _context;

    public GetEventWaitlistQueryHandler(IEventsDbContext context)
    {
        _context = context;
    }

    public async Task<List<WaitlistEntryDto>> Handle(GetEventWaitlistQuery request, CancellationToken cancellationToken)
    {
        var eventExists = await _context.Events.AnyAsync(e => e.Id == request.EventId, cancellationToken);
        if (!eventExists)
            throw new NotFoundException("Etkinlik bulunamadı.");

        return await _context.EventWaitlistEntries
            .AsNoTracking()
            .Where(w => w.EventId == request.EventId)
            .OrderBy(w => w.JoinedAt)
            .Select(w => new WaitlistEntryDto(w.UserId, w.JoinedAt))
            .ToListAsync(cancellationToken);
    }
}
