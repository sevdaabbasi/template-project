using BuildingBlocks.Application.Abstractions;
using BuildingBlocks.Domain.Exceptions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Modules.Identity.Application.Abstractions;

namespace Modules.Identity.Application.Features.Users;

public record DeactivateAccountCommand(Guid UserId, string AccessToken) : ICommand;

public class DeactivateAccountCommandValidator : AbstractValidator<DeactivateAccountCommand>
{
    public DeactivateAccountCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty().WithMessage("Kullanıcı kimliği zorunludur.");
    }
}

public class DeactivateAccountCommandHandler : ICommandHandler<DeactivateAccountCommand>
{
    private readonly IIdentityDbContext _context;
    private readonly ITokenBlacklistService _blacklistService;
    private readonly IFirebaseTokenService _firebaseTokenService;
    private readonly IFirestoreChatUserSyncService _chatUserSyncService;

    public DeactivateAccountCommandHandler(
        IIdentityDbContext context,
        ITokenBlacklistService blacklistService,
        IFirebaseTokenService firebaseTokenService,
        IFirestoreChatUserSyncService chatUserSyncService)
    {
        _context = context;
        _blacklistService = blacklistService;
        _firebaseTokenService = firebaseTokenService;
        _chatUserSyncService = chatUserSyncService;
    }

    public async Task Handle(DeactivateAccountCommand request, CancellationToken cancellationToken)
    {
        var user = await _context.Users
            .Include(u => u.RefreshTokens)
            .FirstOrDefaultAsync(u => u.Id == request.UserId && !u.IsDeleted, cancellationToken);

        if (user is null)
            throw new NotFoundException("Kullanıcı bulunamadı.");

        if (!user.IsActive)
            throw new InvalidOperationException("Hesap zaten dondurulmuş.");

        user.Deactivate();
        await _context.SaveChangesAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(request.AccessToken))
            await _blacklistService.BlacklistTokenAsync(request.AccessToken, TimeSpan.FromHours(24));

        await _firebaseTokenService.RevokeTokensAsync(user.Id, cancellationToken);
        await _chatUserSyncService.SyncUserStatusAsync(user, isActive: false, cancellationToken);
    }
}

public record DeleteAccountCommand(Guid UserId, string AccessToken) : ICommand;

public class DeleteAccountCommandValidator : AbstractValidator<DeleteAccountCommand>
{
    public DeleteAccountCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty().WithMessage("Kullanıcı kimliği zorunludur.");
    }
}

public class DeleteAccountCommandHandler : ICommandHandler<DeleteAccountCommand>
{
    private readonly IIdentityDbContext _context;
    private readonly ITokenBlacklistService _blacklistService;
    private readonly IFirebaseTokenService _firebaseTokenService;
    private readonly IFirestoreChatUserSyncService _chatUserSyncService;

    public DeleteAccountCommandHandler(
        IIdentityDbContext context,
        ITokenBlacklistService blacklistService,
        IFirebaseTokenService firebaseTokenService,
        IFirestoreChatUserSyncService chatUserSyncService)
    {
        _context = context;
        _blacklistService = blacklistService;
        _firebaseTokenService = firebaseTokenService;
        _chatUserSyncService = chatUserSyncService;
    }

    public async Task Handle(DeleteAccountCommand request, CancellationToken cancellationToken)
    {
        var user = await _context.Users
            .Include(u => u.RefreshTokens)
            .Include(u => u.UserInterests)
            .FirstOrDefaultAsync(u => u.Id == request.UserId && !u.IsDeleted, cancellationToken);

        if (user is null)
            throw new NotFoundException("Kullanıcı bulunamadı.");

        user.DeleteAndAnonymize();
        await _context.SaveChangesAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(request.AccessToken))
            await _blacklistService.BlacklistTokenAsync(request.AccessToken, TimeSpan.FromHours(24));

        await _firebaseTokenService.RevokeTokensAsync(user.Id, cancellationToken);
        await _chatUserSyncService.SyncUserStatusAsync(user, isActive: false, cancellationToken);
    }
}
