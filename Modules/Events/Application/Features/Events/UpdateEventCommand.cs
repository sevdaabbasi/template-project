using BuildingBlocks.Application.Abstractions;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Exceptions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Modules.Events.Application.Abstractions;
using Modules.Events.Application.Common;
using Modules.Events.Application.DTOs;

namespace Modules.Events.Application.Features.Events;

public record UpdateEventCommand(
    Guid EventId,
    Guid OrganizerId,
    string Title,
    DateTime EventDate,
    string LocationUrl,
    string? LocationName = null,
    int? CityId = null,
    int? InterestId = null,
    int? Capacity = null,
    bool IsPaid = false,
    decimal? Price = null,
    string? GroupChatUrl = null,
    string? ExtraNotes = null,
    List<CreateEventRuleRequest>? Rules = null,
    double? Latitude = null,
    double? Longitude = null
) : ICommand<EventDto>;

public class UpdateEventCommandValidator : AbstractValidator<UpdateEventCommand>
{
    public UpdateEventCommandValidator()
    {
        RuleFor(x => x.EventId).NotEmpty().WithMessage("Etkinlik kimliği zorunludur.");
        RuleFor(x => x.OrganizerId).NotEmpty().WithMessage("Organizatör kimliği zorunludur.");
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Etkinlik başlığı boş bırakılamaz.")
            .MaximumLength(200).WithMessage("Etkinlik başlığı en fazla 200 karakter olabilir.");
        RuleFor(x => x.EventDate)
            .GreaterThan(DateTime.UtcNow).WithMessage("Etkinlik tarihi gelecekte bir zaman olmalıdır.");
        RuleFor(x => x.LocationUrl)
            .NotEmpty().WithMessage("Konum linki boş bırakılamaz.")
            .MaximumLength(1000).WithMessage("Konum linki en fazla 1000 karakter olabilir.");
        RuleFor(x => x.LocationName)
            .MaximumLength(200).WithMessage("Konum adı en fazla 200 karakter olabilir.");
        RuleFor(x => x.CityId)
            .GreaterThan(0).When(x => x.CityId.HasValue).WithMessage("Geçerli bir şehir kimliği giriniz.");
        RuleFor(x => x.InterestId)
            .GreaterThan(0).When(x => x.InterestId.HasValue).WithMessage("Geçerli bir ilgi alanı kimliği giriniz.");
        RuleFor(x => x.Capacity)
            .GreaterThan(0).When(x => x.Capacity.HasValue).WithMessage("Kontenjan en az 1 kişi olmalıdır.");
        RuleFor(x => x.Price)
            .NotNull().WithMessage("Ücretli etkinliklerde fiyat belirtilmelidir.")
            .GreaterThan(0).WithMessage("Ücretli etkinliklerde geçerli bir fiyat belirtilmelidir.")
            .When(x => x.IsPaid);
        RuleFor(x => x.GroupChatUrl)
            .MaximumLength(1000).WithMessage("Grup sohbet linki en fazla 1000 karakter olabilir.");
        RuleFor(x => x.ExtraNotes)
            .MaximumLength(2000).WithMessage("Ek notlar en fazla 2000 karakter olabilir.");
        RuleForEach(x => x.Rules).ChildRules(rule =>
        {
            rule.RuleFor(r => r.RuleText)
                .NotEmpty().WithMessage("Kural metni boş bırakılamaz.")
                .MaximumLength(300).WithMessage("Kural metni en fazla 300 karakter olabilir.");
        }).When(x => x.Rules != null);
    }
}

public class UpdateEventCommandHandler : ICommandHandler<UpdateEventCommand, EventDto>
{
    private readonly IEventsDbContext _context;
    private readonly IEventDispatcher? _eventDispatcher;

    public UpdateEventCommandHandler(IEventsDbContext context, IEventDispatcher? eventDispatcher = null)
    {
        _context = context;
        _eventDispatcher = eventDispatcher;
    }

    public async Task<EventDto> Handle(UpdateEventCommand request, CancellationToken cancellationToken)
    {
        var ev = await _context.Events
            .Include(e => e.Rules)
            .Include(e => e.Participants)
            .FirstOrDefaultAsync(e => e.Id == request.EventId, cancellationToken);

        if (ev is null)
            throw new NotFoundException("Etkinlik bulunamadı.");

        if (ev.OrganizerId != request.OrganizerId)
            throw new InvalidOperationException("Yalnızca etkinliği oluşturan organizatör güncelleyebilir.");

        ev.UpdateDetails(
            request.Title,
            request.EventDate,
            request.LocationUrl,
            request.LocationName,
            request.CityId,
            request.InterestId,
            request.Capacity,
            request.IsPaid,
            request.Price,
            request.GroupChatUrl,
            request.ExtraNotes,
            request.Latitude,
            request.Longitude);

        if (request.Rules is not null)
        {
            ev.ClearRules();
            foreach (var rule in request.Rules)
            {
                ev.AddRule(rule.RuleText, rule.IsCustom);
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        if (_eventDispatcher is not null)
        {
            await _eventDispatcher.PublishAsync(
                new EventChatUpdatedIntegrationEvent(ev.Id, ev.Title),
                cancellationToken);
        }

        return EventMapper.ToDto(ev, request.OrganizerId);
    }
}
