using BuildingBlocks.Application.Abstractions;
using BuildingBlocks.Application.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Modules.Identity.Application.Features.Admin;
using Modules.Identity.Domain.Enums;

namespace Modules.Identity.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize]
public class AdminController : ControllerBase
{
    private readonly ISender _sender;

    public AdminController(ISender sender)
    {
        _sender = sender;
    }

    /// <summary>
    /// Kullanıcının sistem rolünü günceller (Yalnızca Admin).
    /// </summary>
    [HttpPut("users/{id:guid}/role")]
    [Authorize(Roles = AuthRoles.Admin)]
    public async Task<IActionResult> UpdateUserRole(
        [FromRoute] Guid id,
        [FromBody] UpdateUserRoleRequest request,
        CancellationToken cancellationToken)
    {
        await _sender.Send(new UpdateUserRoleCommand(id, request.Role), cancellationToken);
        return Ok(new { message = "Kullanıcı rolü güncellendi." });
    }

    /// <summary>
    /// Kullanıcı hesabını askıya alır veya tekrar aktifleştirir (Admin / Moderatör).
    /// </summary>
    [HttpPut("users/{id:guid}/status")]
    [Authorize(Roles = AuthRoles.ModeratorOrAdmin)]
    public async Task<IActionResult> SetUserStatus(
        [FromRoute] Guid id,
        [FromBody] SetUserStatusRequest request,
        CancellationToken cancellationToken)
    {
        await _sender.Send(new SetUserActiveStatusCommand(id, request.IsActive), cancellationToken);
        return Ok(new { message = request.IsActive ? "Kullanıcı aktifleştirildi." : "Kullanıcı askıya alındı." });
    }

    /// <summary>
    /// Kullanıcı şikayetlerini listeler (Admin / Moderatör).
    /// </summary>
    [HttpGet("reports")]
    [Authorize(Roles = AuthRoles.ModeratorOrAdmin)]
    public async Task<ActionResult<List<UserReportDto>>> GetReports(
        [FromQuery] ReportStatus? status,
        CancellationToken cancellationToken)
    {
        var result = await _sender.Send(new GetUserReportsQuery(status), cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Bir kullanıcı şikayetini sonuçlandırır (Admin / Moderatör).
    /// </summary>
    [HttpPut("reports/{id:guid}")]
    [Authorize(Roles = AuthRoles.ModeratorOrAdmin)]
    public async Task<IActionResult> ReviewReport(
        [FromRoute] Guid id,
        [FromBody] ReviewReportRequest request,
        CancellationToken cancellationToken)
    {
        var reviewerId = User.GetUserId();
        await _sender.Send(new ReviewUserReportCommand(id, reviewerId, request.Status), cancellationToken);
        return Ok(new { message = "Şikayet değerlendirildi." });
    }
}

public record UpdateUserRoleRequest(UserRole Role);
public record SetUserStatusRequest(bool IsActive);
public record ReviewReportRequest(ReportStatus Status);
