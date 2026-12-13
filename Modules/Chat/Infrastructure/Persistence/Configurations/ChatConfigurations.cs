using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Modules.Chat.Domain.Entities;

namespace Modules.Chat.Infrastructure.Persistence.Configurations;

public class ChatRoomConfiguration : IEntityTypeConfiguration<ChatRoom>
{
    public void Configure(EntityTypeBuilder<ChatRoom> builder)
    {
        builder.ToTable("ChatRooms", "chat");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.HasIndex(r => r.EventId)
            .IsUnique();

        builder.Property(r => r.FirestoreChatId)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(r => r.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.HasMany(r => r.Participants)
            .WithOne()
            .HasForeignKey(p => p.ChatRoomId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Ignore(r => r.DomainEvents);
    }
}

public class ChatRoomParticipantConfiguration : IEntityTypeConfiguration<ChatRoomParticipant>
{
    public void Configure(EntityTypeBuilder<ChatRoomParticipant> builder)
    {
        builder.ToTable("ChatRoomParticipants", "chat");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.HasIndex(p => new { p.ChatRoomId, p.UserId })
            .IsUnique();
    }
}
