using BuildingBlocks.Application.Abstractions;
using BuildingBlocks.Domain.Exceptions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Modules.Events.Application.Abstractions;
using Modules.Events.Application.DTOs;

namespace Modules.Events.Application.Features.Events;

public record AddEventReviewCommand(
    Guid EventId,
    Guid UserId,
    int Rating,
    string? Comment = null
) : ICommand<EventReviewDto>;

public class AddEventReviewCommandValidator : AbstractValidator<AddEventReviewCommand>
{
    public AddEventReviewCommandValidator()
    {
        RuleFor(x => x.EventId).NotEmpty().WithMessage("Etkinlik kimliği zorunludur.");
        RuleFor(x => x.UserId).NotEmpty().WithMessage("Kullanıcı kimliği zorunludur.");
        RuleFor(x => x.Rating).InclusiveBetween(1, 5).WithMessage("Puan 1 ile 5 arasında olmalıdır.");
        RuleFor(x => x.Comment)
            .MaximumLength(1000).WithMessage("Değerlendirme yorumu en fazla 1000 karakter olabilir.");
    }
}

public class AddEventReviewCommandHandler : ICommandHandler<AddEventReviewCommand, EventReviewDto>
{
    private readonly IEventsDbContext _context;

    public AddEventReviewCommandHandler(IEventsDbContext context)
    {
        _context = context;
    }

    public async Task<EventReviewDto> Handle(AddEventReviewCommand request, CancellationToken cancellationToken)
    {
        var ev = await _context.Events
            .Include(e => e.Participants)
            .Include(e => e.Reviews)
            .FirstOrDefaultAsync(e => e.Id == request.EventId, cancellationToken);

        if (ev is null)
            throw new NotFoundException("Etkinlik bulunamadı.");

        var review = ev.AddReview(request.UserId, request.Rating, request.Comment);
        await _context.SaveChangesAsync(cancellationToken);

        return new EventReviewDto(review.Id, review.UserId, review.Rating, review.Comment, review.CreatedAt);
    }
}

public record GetEventReviewsQuery(Guid EventId) : IQuery<EventReviewsSummaryDto>;

public class GetEventReviewsQueryValidator : AbstractValidator<GetEventReviewsQuery>
{
    public GetEventReviewsQueryValidator()
    {
        RuleFor(x => x.EventId).NotEmpty().WithMessage("Etkinlik kimliği zorunludur.");
    }
}

public class GetEventReviewsQueryHandler : IQueryHandler<GetEventReviewsQuery, EventReviewsSummaryDto>
{
    private readonly IEventsDbContext _context;

    public GetEventReviewsQueryHandler(IEventsDbContext context)
    {
        _context = context;
    }

    public async Task<EventReviewsSummaryDto> Handle(GetEventReviewsQuery request, CancellationToken cancellationToken)
    {
        var eventExists = await _context.Events.AnyAsync(e => e.Id == request.EventId, cancellationToken);
        if (!eventExists)
            throw new NotFoundException("Etkinlik bulunamadı.");

        var reviews = await _context.EventReviews
            .AsNoTracking()
            .Where(r => r.EventId == request.EventId)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new EventReviewDto(r.Id, r.UserId, r.Rating, r.Comment, r.CreatedAt))
            .ToListAsync(cancellationToken);

        var average = reviews.Count == 0 ? 0.0 : Math.Round(reviews.Average(r => r.Rating), 2);
        return new EventReviewsSummaryDto(average, reviews.Count, reviews);
    }
}
