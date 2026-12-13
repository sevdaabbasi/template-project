using BuildingBlocks.Application.Abstractions;
using BuildingBlocks.Domain.Exceptions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Modules.Identity.Application.Abstractions;
using Modules.Identity.Domain.Enums;

namespace Modules.Identity.Application.Features.Admin;

public record UserReportDto(
    Guid Id,
    Guid ReporterId,
    Guid ReportedUserId,
    string Reason,
    string? Details,
    ReportStatus Status,
    Guid? ReviewedBy,
    DateTime? ReviewedAt,
    DateTime CreatedAt
);

public record UpdateUserRoleCommand(Guid TargetUserId, UserRole Role) : ICommand;

public class UpdateUserRoleCommandValidator : AbstractValidator<UpdateUserRoleCommand>
{
    public UpdateUserRoleCommandValidator()
    {
        RuleFor(x => x.TargetUserId).NotEmpty().WithMessage("Kullanıcı kimliği zorunludur.");
        RuleFor(x => x.Role).IsInEnum().WithMessage("Geçerli bir rol seçiniz.");
    }
}

public class UpdateUserRoleCommandHandler : ICommandHandler<UpdateUserRoleCommand>
{
    private readonly IIdentityDbContext _context;

    public UpdateUserRoleCommandHandler(IIdentityDbContext context)
    {
        _context = context;
    }

    public async Task Handle(UpdateUserRoleCommand request, CancellationToken cancellationToken)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Id == request.TargetUserId && !u.IsDeleted, cancellationToken);

        if (user is null)
            throw new NotFoundException("Kullanıcı bulunamadı.");

        user.ChangeRole(request.Role);
        await _context.SaveChangesAsync(cancellationToken);
    }
}

public record SetUserActiveStatusCommand(Guid TargetUserId, bool IsActive) : ICommand;

public class SetUserActiveStatusCommandValidator : AbstractValidator<SetUserActiveStatusCommand>
{
    public SetUserActiveStatusCommandValidator()
    {
        RuleFor(x => x.TargetUserId).NotEmpty().WithMessage("Kullanıcı kimliği zorunludur.");
    }
}

public class SetUserActiveStatusCommandHandler : ICommandHandler<SetUserActiveStatusCommand>
{
    private readonly IIdentityDbContext _context;
    private readonly IFirebaseTokenService _firebaseTokenService;
    private readonly IFirestoreChatUserSyncService _chatUserSyncService;

    public SetUserActiveStatusCommandHandler(
        IIdentityDbContext context,
        IFirebaseTokenService firebaseTokenService,
        IFirestoreChatUserSyncService chatUserSyncService)
    {
        _context = context;
        _firebaseTokenService = firebaseTokenService;
        _chatUserSyncService = chatUserSyncService;
    }

    public async Task Handle(SetUserActiveStatusCommand request, CancellationToken cancellationToken)
    {
        var user = await _context.Users
            .Include(u => u.RefreshTokens)
            .FirstOrDefaultAsync(u => u.Id == request.TargetUserId && !u.IsDeleted, cancellationToken);

        if (user is null)
            throw new NotFoundException("Kullanıcı bulunamadı.");

        user.SetActiveStatus(request.IsActive);
        await _context.SaveChangesAsync(cancellationToken);

        if (!request.IsActive)
            await _firebaseTokenService.RevokeTokensAsync(user.Id, cancellationToken);

        await _chatUserSyncService.SyncUserStatusAsync(user, request.IsActive, cancellationToken);
    }
}

public record GetUserReportsQuery(ReportStatus? Status = null) : IQuery<List<UserReportDto>>;

public class GetUserReportsQueryValidator : AbstractValidator<GetUserReportsQuery>
{
    public GetUserReportsQueryValidator()
    {
        RuleFor(x => x.Status)
            .IsInEnum().When(x => x.Status.HasValue)
            .WithMessage("Geçerli bir şikayet durumu seçiniz.");
    }
}

public class GetUserReportsQueryHandler : IQueryHandler<GetUserReportsQuery, List<UserReportDto>>
{
    private readonly IIdentityDbContext _context;

    public GetUserReportsQueryHandler(IIdentityDbContext context)
    {
        _context = context;
    }

    public async Task<List<UserReportDto>> Handle(GetUserReportsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.UserReports.AsNoTracking();

        if (request.Status.HasValue)
            query = query.Where(r => r.Status == request.Status.Value);

        return await query
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new UserReportDto(
                r.Id,
                r.ReporterId,
                r.ReportedUserId,
                r.Reason,
                r.Details,
                r.Status,
                r.ReviewedBy,
                r.ReviewedAt,
                r.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}

public record ReviewUserReportCommand(Guid ReportId, Guid ReviewerId, ReportStatus Status) : ICommand;

public class ReviewUserReportCommandValidator : AbstractValidator<ReviewUserReportCommand>
{
    public ReviewUserReportCommandValidator()
    {
        RuleFor(x => x.ReportId).NotEmpty().WithMessage("Şikayet kimliği zorunludur.");
        RuleFor(x => x.ReviewerId).NotEmpty().WithMessage("İnceleyen yönetici kimliği zorunludur.");
        RuleFor(x => x.Status)
            .IsInEnum().WithMessage("Geçerli bir şikayet durumu seçiniz.")
            .NotEqual(ReportStatus.Pending).WithMessage("Şikayet durumu beklemede olarak ayarlanamaz.");
    }
}

public class ReviewUserReportCommandHandler : ICommandHandler<ReviewUserReportCommand>
{
    private readonly IIdentityDbContext _context;

    public ReviewUserReportCommandHandler(IIdentityDbContext context)
    {
        _context = context;
    }

    public async Task Handle(ReviewUserReportCommand request, CancellationToken cancellationToken)
    {
        var report = await _context.UserReports
            .FirstOrDefaultAsync(r => r.Id == request.ReportId, cancellationToken);

        if (report is null)
            throw new NotFoundException("Şikayet kaydı bulunamadı.");

        report.Review(request.ReviewerId, request.Status);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
