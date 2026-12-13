using BuildingBlocks.Application.Abstractions;
using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Modules.Chat.Application.Abstractions;
using Modules.Chat.Domain.Entities;

namespace Modules.Chat.Infrastructure.Persistence;

public class ChatDbContext : AppDbContextBase, IChatDbContext
{
    public DbSet<ChatRoom> ChatRooms => Set<ChatRoom>();
    public DbSet<ChatRoomParticipant> ChatRoomParticipants => Set<ChatRoomParticipant>();

    public ChatDbContext(
        DbContextOptions<ChatDbContext> options,
        IEventDispatcher? eventDispatcher = null) : base(options, eventDispatcher)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("chat");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ChatDbContext).Assembly);
    }
}
