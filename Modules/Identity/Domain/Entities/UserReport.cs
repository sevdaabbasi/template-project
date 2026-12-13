using BuildingBlocks.Domain;
using Modules.Identity.Domain.Enums;

namespace Modules.Identity.Domain.Entities;

public class UserReport : Entity<Guid>
{
    public Guid ReporterId { get; private set; }
    public Guid ReportedUserId { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public string? Details { get; private set; }
    public ReportStatus Status { get; private set; } = ReportStatus.Pending;
    public Guid? ReviewedBy { get; private set; }
    public DateTime? ReviewedAt { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private UserReport() { }

    public UserReport(Guid reporterId, Guid reportedUserId, string reason, string? details = null)
    {
        Id = Guid.NewGuid();
        ReporterId = reporterId;
        ReportedUserId = reportedUserId;
        Reason = reason.Trim();
        Details = details?.Trim();
        Status = ReportStatus.Pending;
        CreatedAt = DateTime.UtcNow;
    }

    public void Review(Guid reviewerId, ReportStatus status)
    {
        if (status == ReportStatus.Pending)
            throw new InvalidOperationException("Şikayet durumu tekrar beklemede yapılamaz.");

        Status = status;
        ReviewedBy = reviewerId;
        ReviewedAt = DateTime.UtcNow;
    }
}
