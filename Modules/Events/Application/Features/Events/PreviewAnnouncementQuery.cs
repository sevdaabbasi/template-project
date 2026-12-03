using BuildingBlocks.Application.Abstractions;
using FluentValidation;
using Modules.Events.Domain.Entities;

namespace Modules.Events.Application.Features.Events;

public record PreviewAnnouncementQuery(
    string Title,
    DateTime EventDate,
    string? LocationName = null,
    string? LocationUrl = null,
    int? Capacity = null,
    bool IsPaid = false,
    decimal? Price = null,
    List<string>? Rules = null,
    string? ExtraNotes = null,
    string? GroupChatUrl = null
) : IQuery<string>;

public class PreviewAnnouncementQueryValidator : AbstractValidator<PreviewAnnouncementQuery>
{
    public PreviewAnnouncementQueryValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Etkinlik başlığı boş bırakılamaz.")
            .MaximumLength(200).WithMessage("Etkinlik başlığı en fazla 200 karakter olabilir.");

        RuleFor(x => x.LocationName)
            .MaximumLength(200).WithMessage("Konum adı en fazla 200 karakter olabilir.");

        RuleFor(x => x.LocationUrl)
            .MaximumLength(1000).WithMessage("Konum linki en fazla 1000 karakter olabilir.");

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
    }
}

public class PreviewAnnouncementQueryHandler : IQueryHandler<PreviewAnnouncementQuery, string>
{
    public Task<string> Handle(PreviewAnnouncementQuery request, CancellationToken cancellationToken)
    {
        var text = Event.BuildWhatsAppAnnouncement(
            request.Title,
            request.EventDate,
            request.LocationName,
            request.LocationUrl,
            request.Capacity,
            request.IsPaid,
            request.Price,
            request.Rules,
            request.ExtraNotes,
            request.GroupChatUrl
        );

        return Task.FromResult(text);
    }
}
