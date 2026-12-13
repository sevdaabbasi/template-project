using BuildingBlocks.Application.Abstractions;
using BuildingBlocks.Application.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Modules.Chat.Application.DTOs;
using Modules.Chat.Application.Features.Rooms;

namespace Modules.Chat.Api.Controllers;

[ApiController]
[Route("api/chat")]
[Authorize]
public class ChatController : ControllerBase
{
    private readonly ISender _sender;

    public ChatController(ISender sender)
    {
        _sender = sender;
    }

    /// <summary>
    /// Giriş yapan kullanıcının aktif etkinlik sohbet odalarını listeler.
    /// </summary>
    [HttpGet("rooms")]
    public async Task<ActionResult<List<ChatRoomDto>>> GetMyRooms(CancellationToken cancellationToken)
    {
        var currentUserId = User.GetUserId();
        var result = await _sender.Send(new GetMyChatRoomsQuery(currentUserId), cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Belirtilen etkinliğe ait sohbet odası detayını, üyelerini ve Firestore yolunu getirir.
    /// </summary>
    [HttpGet("events/{eventId:guid}")]
    public async Task<ActionResult<EventChatDetailDto>> GetEventChatRoom(
        [FromRoute] Guid eventId,
        CancellationToken cancellationToken)
    {
        var currentUserId = User.GetUserId();
        var result = await _sender.Send(new GetEventChatRoomQuery(eventId, currentUserId), cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Etkinlik sohbet odasındaki bir katılımcıyı susturur veya susturmayı kaldırır (Organizatör / Moderatör / Admin).
    /// </summary>
    [HttpPut("events/{eventId:guid}/members/{targetUserId:guid}/mute")]
    public async Task<ActionResult<ChatParticipantDto>> MuteParticipant(
        [FromRoute] Guid eventId,
        [FromRoute] Guid targetUserId,
        [FromBody] MuteChatParticipantRequest request,
        CancellationToken cancellationToken)
    {
        var currentUserId = User.GetUserId();
        var isModeratorOrAdmin = User.IsInRole(AuthRoles.Admin) || User.IsInRole(AuthRoles.Moderator);

        var result = await _sender.Send(
            new MuteChatParticipantCommand(
                eventId,
                currentUserId,
                isModeratorOrAdmin,
                targetUserId,
                request.CanSend,
                request.DurationMinutes),
            cancellationToken);

        return Ok(result);
    }
}

public record MuteChatParticipantRequest(bool CanSend, int? DurationMinutes = null);
