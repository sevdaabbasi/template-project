using BuildingBlocks.Application.Abstractions;
using BuildingBlocks.Domain.Exceptions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Modules.Events.Application.Abstractions;
using Modules.Events.Application.DTOs;

namespace Modules.Events.Application.Features.Events;

public record AddEventCommentCommand(
    Guid EventId,
    Guid UserId,
    string Content,
    Guid? ParentCommentId = null
) : ICommand<EventCommentDto>;

public class AddEventCommentCommandValidator : AbstractValidator<AddEventCommentCommand>
{
    public AddEventCommentCommandValidator()
    {
        RuleFor(x => x.EventId).NotEmpty().WithMessage("Etkinlik kimliği zorunludur.");
        RuleFor(x => x.UserId).NotEmpty().WithMessage("Kullanıcı kimliği zorunludur.");
        RuleFor(x => x.Content)
            .NotEmpty().WithMessage("Yorum içeriği boş bırakılamaz.")
            .MaximumLength(1000).WithMessage("Yorum içeriği en fazla 1000 karakter olabilir.");
    }
}

public class AddEventCommentCommandHandler : ICommandHandler<AddEventCommentCommand, EventCommentDto>
{
    private readonly IEventsDbContext _context;

    public AddEventCommentCommandHandler(IEventsDbContext context)
    {
        _context = context;
    }

    public async Task<EventCommentDto> Handle(AddEventCommentCommand request, CancellationToken cancellationToken)
    {
        var ev = await _context.Events
            .Include(e => e.Comments)
            .FirstOrDefaultAsync(e => e.Id == request.EventId, cancellationToken);

        if (ev is null)
            throw new NotFoundException("Etkinlik bulunamadı.");

        var comment = ev.AddComment(request.UserId, request.Content, request.ParentCommentId);
        await _context.SaveChangesAsync(cancellationToken);

        return new EventCommentDto(comment.Id, comment.UserId, comment.ParentCommentId, comment.Content, comment.CreatedAt);
    }
}

public record DeleteEventCommentCommand(Guid EventId, Guid CommentId, Guid UserId) : ICommand;

public class DeleteEventCommentCommandValidator : AbstractValidator<DeleteEventCommentCommand>
{
    public DeleteEventCommentCommandValidator()
    {
        RuleFor(x => x.EventId).NotEmpty().WithMessage("Etkinlik kimliği zorunludur.");
        RuleFor(x => x.CommentId).NotEmpty().WithMessage("Yorum kimliği zorunludur.");
        RuleFor(x => x.UserId).NotEmpty().WithMessage("Kullanıcı kimliği zorunludur.");
    }
}

public class DeleteEventCommentCommandHandler : ICommandHandler<DeleteEventCommentCommand>
{
    private readonly IEventsDbContext _context;

    public DeleteEventCommentCommandHandler(IEventsDbContext context)
    {
        _context = context;
    }

    public async Task Handle(DeleteEventCommentCommand request, CancellationToken cancellationToken)
    {
        var ev = await _context.Events
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == request.EventId, cancellationToken);

        if (ev is null)
            throw new NotFoundException("Etkinlik bulunamadı.");

        var comment = await _context.EventComments
            .FirstOrDefaultAsync(c => c.Id == request.CommentId && c.EventId == request.EventId && !c.IsDeleted, cancellationToken);

        if (comment is null)
            throw new NotFoundException("Yorum bulunamadı.");

        if (comment.UserId != request.UserId && ev.OrganizerId != request.UserId)
            throw new InvalidOperationException("Yalnızca yorum sahibi veya etkinlik organizatörü yorumu silebilir.");

        comment.SoftDelete();
        await _context.SaveChangesAsync(cancellationToken);
    }
}

public record GetEventCommentsQuery(Guid EventId) : IQuery<List<EventCommentDto>>;

public class GetEventCommentsQueryValidator : AbstractValidator<GetEventCommentsQuery>
{
    public GetEventCommentsQueryValidator()
    {
        RuleFor(x => x.EventId).NotEmpty().WithMessage("Etkinlik kimliği zorunludur.");
    }
}

public class GetEventCommentsQueryHandler : IQueryHandler<GetEventCommentsQuery, List<EventCommentDto>>
{
    private readonly IEventsDbContext _context;

    public GetEventCommentsQueryHandler(IEventsDbContext context)
    {
        _context = context;
    }

    public async Task<List<EventCommentDto>> Handle(GetEventCommentsQuery request, CancellationToken cancellationToken)
    {
        var eventExists = await _context.Events.AnyAsync(e => e.Id == request.EventId, cancellationToken);
        if (!eventExists)
            throw new NotFoundException("Etkinlik bulunamadı.");

        return await _context.EventComments
            .AsNoTracking()
            .Where(c => c.EventId == request.EventId && !c.IsDeleted)
            .OrderBy(c => c.CreatedAt)
            .Select(c => new EventCommentDto(c.Id, c.UserId, c.ParentCommentId, c.Content, c.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}
