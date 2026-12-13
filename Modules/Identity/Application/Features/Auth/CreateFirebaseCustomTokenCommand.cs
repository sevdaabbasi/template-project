using BuildingBlocks.Application.Abstractions;
using BuildingBlocks.Domain.Exceptions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Modules.Identity.Application.Abstractions;
using Modules.Identity.Application.DTOs;

namespace Modules.Identity.Application.Features.Auth;

public record CreateFirebaseCustomTokenCommand(Guid UserId) : ICommand<FirebaseTokenResponseDto>;

public class CreateFirebaseCustomTokenCommandValidator : AbstractValidator<CreateFirebaseCustomTokenCommand>
{
    public CreateFirebaseCustomTokenCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty().WithMessage("Kullanıcı kimliği zorunludur.");
    }
}

public class CreateFirebaseCustomTokenCommandHandler : ICommandHandler<CreateFirebaseCustomTokenCommand, FirebaseTokenResponseDto>
{
    private readonly IIdentityDbContext _context;
    private readonly IFirebaseTokenService _firebaseTokenService;

    public CreateFirebaseCustomTokenCommandHandler(
        IIdentityDbContext context,
        IFirebaseTokenService firebaseTokenService)
    {
        _context = context;
        _firebaseTokenService = firebaseTokenService;
    }

    public async Task<FirebaseTokenResponseDto> Handle(
        CreateFirebaseCustomTokenCommand request,
        CancellationToken cancellationToken)
    {
        var user = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);

        if (user is null)
            throw new NotFoundException("Kullanıcı bulunamadı.");

        if (!user.IsActive)
            throw new UnauthorizedAccessException("Hesabınız aktif değil.");

        var customToken = await _firebaseTokenService.CreateCustomTokenAsync(user, cancellationToken);

        return new FirebaseTokenResponseDto(
            CustomToken: customToken,
            ExpiresInSeconds: 3600,
            ExpiresAt: DateTime.UtcNow.AddHours(1)
        );
    }
}
