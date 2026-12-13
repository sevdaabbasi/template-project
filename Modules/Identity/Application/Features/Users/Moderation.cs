using BuildingBlocks.Application.Abstractions;
using BuildingBlocks.Domain.Exceptions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Modules.Identity.Application.Abstractions;
using Modules.Identity.Domain.Entities;

namespace Modules.Identity.Application.Features.Users;

public record BlockedUserDto(
    Guid UserId,
    string FullName,
    string? AvatarUrl,
    DateTime BlockedAt
);

#region Block / Unblock User
public record BlockUserCommand(Guid BlockerId, Guid BlockedId) : ICommand<bool>;

public class BlockUserCommandValidator : AbstractValidator<BlockUserCommand>
{
    public BlockUserCommandValidator()
    {
        RuleFor(x => x.BlockerId).NotEmpty().WithMessage("Engelleyen kullanıcı kimliği zorunludur.");
        RuleFor(x => x.BlockedId).NotEmpty().WithMessage("Engellenecek kullanıcı kimliği zorunludur.");
        RuleFor(x => x).Must(x => x.BlockerId != x.BlockedId)
            .WithMessage("Kendinizi engelleyemezsiniz.");
    }
}

public class BlockUserCommandHandler : ICommandHandler<BlockUserCommand, bool>
{
    private readonly IIdentityDbContext _context;

    public BlockUserCommandHandler(IIdentityDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(BlockUserCommand request, CancellationToken cancellationToken)
    {
        var targetExists = await _context.Users
            .AnyAsync(u => u.Id == request.BlockedId && !u.IsDeleted, cancellationToken);

        if (!targetExists)
            throw new NotFoundException("Kullanıcı bulunamadı.");

        var alreadyBlocked = await _context.UserBlocks
            .AnyAsync(b => b.BlockerId == request.BlockerId && b.BlockedId == request.BlockedId, cancellationToken);

        if (alreadyBlocked)
            return true;

        // Karşılıklı takip varsa kaldır
        var followRelations = await _context.UserFollowers
            .Where(f =>
                (f.FollowerId == request.BlockerId && f.FollowedId == request.BlockedId) ||
                (f.FollowerId == request.BlockedId && f.FollowedId == request.BlockerId))
            .ToListAsync(cancellationToken);

        if (followRelations.Count > 0)
        {
            var blocker = await _context.Users.FirstOrDefaultAsync(u => u.Id == request.BlockerId, cancellationToken);
            var blocked = await _context.Users.FirstOrDefaultAsync(u => u.Id == request.BlockedId, cancellationToken);

            foreach (var rel in followRelations)
            {
                if (rel.FollowerId == request.BlockerId)
                {
                    blocker?.DecrementFollowing();
                    blocked?.DecrementFollowers();
                }
                else
                {
                    blocked?.DecrementFollowing();
                    blocker?.DecrementFollowers();
                }

                _context.UserFollowers.Remove(rel);
            }
        }

        await _context.UserBlocks.AddAsync(new UserBlock(request.BlockerId, request.BlockedId), cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        return true;
    }
}

public record UnblockUserCommand(Guid BlockerId, Guid BlockedId) : ICommand<bool>;

public class UnblockUserCommandValidator : AbstractValidator<UnblockUserCommand>
{
    public UnblockUserCommandValidator()
    {
        RuleFor(x => x.BlockerId).NotEmpty().WithMessage("Kullanıcı kimliği zorunludur.");
        RuleFor(x => x.BlockedId).NotEmpty().WithMessage("Engeli kaldırılacak kullanıcı kimliği zorunludur.");
        RuleFor(x => x).Must(x => x.BlockerId != x.BlockedId)
            .WithMessage("Kendinizin engelini kaldıramazsınız.");
    }
}

public class UnblockUserCommandHandler : ICommandHandler<UnblockUserCommand, bool>
{
    private readonly IIdentityDbContext _context;

    public UnblockUserCommandHandler(IIdentityDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UnblockUserCommand request, CancellationToken cancellationToken)
    {
        var block = await _context.UserBlocks
            .FirstOrDefaultAsync(b => b.BlockerId == request.BlockerId && b.BlockedId == request.BlockedId, cancellationToken);

        if (block is null)
            return false;

        _context.UserBlocks.Remove(block);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public record GetBlockedUsersQuery(Guid UserId) : IQuery<List<BlockedUserDto>>;

public class GetBlockedUsersQueryValidator : AbstractValidator<GetBlockedUsersQuery>
{
    public GetBlockedUsersQueryValidator()
    {
        RuleFor(x => x.UserId).NotEmpty().WithMessage("Kullanıcı kimliği zorunludur.");
    }
}

public class GetBlockedUsersQueryHandler : IQueryHandler<GetBlockedUsersQuery, List<BlockedUserDto>>
{
    private readonly IIdentityDbContext _context;

    public GetBlockedUsersQueryHandler(IIdentityDbContext context)
    {
        _context = context;
    }

    public async Task<List<BlockedUserDto>> Handle(GetBlockedUsersQuery request, CancellationToken cancellationToken)
    {
        return await (
            from block in _context.UserBlocks.AsNoTracking()
            join user in _context.Users.AsNoTracking() on block.BlockedId equals user.Id
            where block.BlockerId == request.UserId && !user.IsDeleted
            orderby block.CreatedAt descending
            select new BlockedUserDto(user.Id, user.FullName, user.AvatarUrl, block.CreatedAt)
        ).ToListAsync(cancellationToken);
    }
}
#endregion

#region Report User
public record ReportUserCommand(
    Guid ReporterId,
    Guid ReportedUserId,
    string Reason,
    string? Details = null
) : ICommand<Guid>;

public class ReportUserCommandValidator : AbstractValidator<ReportUserCommand>
{
    public ReportUserCommandValidator()
    {
        RuleFor(x => x.ReporterId).NotEmpty().WithMessage("Şikayet eden kullanıcı kimliği zorunludur.");
        RuleFor(x => x.ReportedUserId).NotEmpty().WithMessage("Şikayet edilen kullanıcı kimliği zorunludur.");
        RuleFor(x => x).Must(x => x.ReporterId != x.ReportedUserId)
            .WithMessage("Kendinizi şikayet edemezsiniz.");
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Şikayet nedeni zorunludur.")
            .MaximumLength(200).WithMessage("Şikayet nedeni en fazla 200 karakter olabilir.");
        RuleFor(x => x.Details)
            .MaximumLength(1000).WithMessage("Şikayet detayı en fazla 1000 karakter olabilir.");
    }
}

public class ReportUserCommandHandler : ICommandHandler<ReportUserCommand, Guid>
{
    private readonly IIdentityDbContext _context;

    public ReportUserCommandHandler(IIdentityDbContext context)
    {
        _context = context;
    }

    public async Task<Guid> Handle(ReportUserCommand request, CancellationToken cancellationToken)
    {
        var targetExists = await _context.Users
            .AnyAsync(u => u.Id == request.ReportedUserId && !u.IsDeleted, cancellationToken);

        if (!targetExists)
            throw new NotFoundException("Şikayet edilen kullanıcı bulunamadı.");

        var report = new UserReport(request.ReporterId, request.ReportedUserId, request.Reason, request.Details);
        await _context.UserReports.AddAsync(report, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        return report.Id;
    }
}
#endregion
