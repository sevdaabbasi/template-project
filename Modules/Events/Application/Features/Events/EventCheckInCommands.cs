using BuildingBlocks.Application.Abstractions;
using BuildingBlocks.Domain.Exceptions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Modules.Events.Application.Abstractions;
using Modules.Events.Application.DTOs;

namespace Modules.Events.Application.Features.Events;

public record GenerateCheckInCodeCommand(Guid EventId, Guid OrganizerId) : ICommand<string>;

public class GenerateCheckInCodeCommandValidator : AbstractValidator<GenerateCheckInCodeCommand>
{
    public GenerateCheckInCodeCommandValidator()
    {
        RuleFor(x => x.EventId).NotEmpty().WithMessage("Etkinlik kimliği zorunludur.");
        RuleFor(x => x.OrganizerId).NotEmpty().WithMessage("Organizatör kimliği zorunludur.");
    }
}

public class GenerateCheckInCodeCommandHandler : ICommandHandler<GenerateCheckInCodeCommand, string>
{
    private readonly IEventsDbContext _context;

    public GenerateCheckInCodeCommandHandler(IEventsDbContext context)
    {
        _context = context;
    }

    public async Task<string> Handle(GenerateCheckInCodeCommand request, CancellationToken cancellationToken)
    {
        var ev = await _context.Events
            .FirstOrDefaultAsync(e => e.Id == request.EventId, cancellationToken);

        if (ev is null)
            throw new NotFoundException("Etkinlik bulunamadı.");

        if (ev.OrganizerId != request.OrganizerId)
            throw new InvalidOperationException("Yalnızca etkinliği oluşturan organizatör check-in kodu üretebilir.");

        var code = ev.GenerateCheckInCode();
        await _context.SaveChangesAsync(cancellationToken);

        return code;
    }
}

public record CheckInEventCommand(
    Guid EventId,
    Guid UserId,
    string CheckInCode,
    double? Latitude = null,
    double? Longitude = null
) : ICommand<CheckInResultDto>;

public class CheckInEventCommandValidator : AbstractValidator<CheckInEventCommand>
{
    public CheckInEventCommandValidator()
    {
        RuleFor(x => x.EventId).NotEmpty().WithMessage("Etkinlik kimliği zorunludur.");
        RuleFor(x => x.UserId).NotEmpty().WithMessage("Kullanıcı kimliği zorunludur.");
        RuleFor(x => x.CheckInCode)
            .NotEmpty().WithMessage("Check-in kodu zorunludur.")
            .MaximumLength(20).WithMessage("Geçersiz check-in kodu.");
        RuleFor(x => x.Latitude)
            .InclusiveBetween(-90, 90).When(x => x.Latitude.HasValue)
            .WithMessage("Geçerli bir enlem değeri giriniz.");
        RuleFor(x => x.Longitude)
            .InclusiveBetween(-180, 180).When(x => x.Longitude.HasValue)
            .WithMessage("Geçerli bir boylam değeri giriniz.");
    }
}

public class CheckInEventCommandHandler : ICommandHandler<CheckInEventCommand, CheckInResultDto>
{
    private readonly IEventsDbContext _context;

    public CheckInEventCommandHandler(IEventsDbContext context)
    {
        _context = context;
    }

    public async Task<CheckInResultDto> Handle(CheckInEventCommand request, CancellationToken cancellationToken)
    {
        var ev = await _context.Events
            .Include(e => e.Participants)
            .FirstOrDefaultAsync(e => e.Id == request.EventId, cancellationToken);

        if (ev is null)
            throw new NotFoundException("Etkinlik bulunamadı.");

        var participant = ev.CheckInParticipant(
            request.UserId,
            request.CheckInCode,
            request.Latitude,
            request.Longitude);

        await _context.SaveChangesAsync(cancellationToken);

        return new CheckInResultDto(ev.Id, participant.UserId, participant.CheckedInAt!.Value);
    }
}
