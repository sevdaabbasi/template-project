using Microsoft.EntityFrameworkCore;
using Modules.Chat.Domain.Entities;

namespace Modules.Chat.Application.Abstractions;

public interface IChatDbContext
{
    DbSet<ChatRoom> ChatRooms { get; }
    DbSet<ChatRoomParticipant> ChatRoomParticipants { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
