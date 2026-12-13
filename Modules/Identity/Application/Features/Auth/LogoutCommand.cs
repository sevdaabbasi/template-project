using BuildingBlocks.Application.Abstractions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Modules.Identity.Application.Abstractions;

namespace Modules.Identity.Application.Features.Auth;

public record LogoutCommand(Guid UserId, string AccessToken, string RefreshToken) : ICommand;

public class LogoutCommandValidator : AbstractValidator<LogoutCommand>
{
    public LogoutCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty().WithMessage("Kullanıcı kimliği zorunludur.");

        RuleFor(x => x)
            .Must(x => !string.IsNullOrWhiteSpace(x.AccessToken) || !string.IsNullOrWhiteSpace(x.RefreshToken))
            .WithMessage("Çıkış yapmak için access token veya refresh token belirtilmelidir.");
    }
}

public class LogoutCommandHandler : ICommandHandler<LogoutCommand>
{
    private readonly IIdentityDbContext _context;
    private readonly ITokenBlacklistService _blacklistService;
    private readonly IFirebaseTokenService _firebaseTokenService;

    public LogoutCommandHandler(
        IIdentityDbContext context,
        ITokenBlacklistService blacklistService,
        IFirebaseTokenService firebaseTokenService)
    {
        _context = context;
        _blacklistService = blacklistService;
        _firebaseTokenService = firebaseTokenService;
    }

    public async Task Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(request.AccessToken))
            await _blacklistService.BlacklistTokenAsync(request.AccessToken, TimeSpan.FromHours(24));

        if (!string.IsNullOrEmpty(request.RefreshToken))
        {
            var token = await _context.RefreshTokens
                .FirstOrDefaultAsync(r => r.Token == request.RefreshToken && r.UserId == request.UserId, cancellationToken);

            token?.Revoke();
            await _context.SaveChangesAsync(cancellationToken);
        }

        await _firebaseTokenService.RevokeTokensAsync(request.UserId, cancellationToken);
    }
}
