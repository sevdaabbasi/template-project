using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Modules.Events.Domain.Entities;

namespace Modules.Events.Infrastructure.Persistence.Configurations;

public class EventConfiguration : IEntityTypeConfiguration<Event>
{
    public void Configure(EntityTypeBuilder<Event> builder)
    {
        builder.ToTable("Events", "events");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.LocationUrl)
            .IsRequired()
            .HasMaxLength(1000);

        builder.Property(e => e.LocationName)
            .HasMaxLength(250);

        builder.Property(e => e.Price)
            .HasPrecision(18, 2);

        builder.Property(e => e.GroupChatUrl)
            .HasMaxLength(1000);

        builder.Property(e => e.ExtraNotes)
            .HasMaxLength(2000);

        builder.Property(e => e.CheckInCode)
            .HasMaxLength(20);

        builder.HasMany(e => e.Rules)
            .WithOne()
            .HasForeignKey(r => r.EventId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(e => e.Participants)
            .WithOne()
            .HasForeignKey(p => p.EventId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(e => e.WaitlistEntries)
            .WithOne()
            .HasForeignKey(w => w.EventId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(e => e.Comments)
            .WithOne()
            .HasForeignKey(c => c.EventId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(e => e.Reviews)
            .WithOne()
            .HasForeignKey(r => r.EventId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Ignore(e => e.DomainEvents);
    }
}

public class EventRuleConfiguration : IEntityTypeConfiguration<EventRule>
{
    public void Configure(EntityTypeBuilder<EventRule> builder)
    {
        builder.ToTable("EventRules", "events");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.RuleText)
            .IsRequired()
            .HasMaxLength(300);
    }
}

public class EventParticipantConfiguration : IEntityTypeConfiguration<EventParticipant>
{
    public void Configure(EntityTypeBuilder<EventParticipant> builder)
    {
        builder.ToTable("EventParticipants", "events");

        builder.HasKey(ep => ep.Id);
        builder.Property(ep => ep.Id).ValueGeneratedNever();

        builder.HasIndex(ep => new { ep.EventId, ep.UserId })
            .IsUnique();
    }
}

public class EventWaitlistEntryConfiguration : IEntityTypeConfiguration<EventWaitlistEntry>
{
    public void Configure(EntityTypeBuilder<EventWaitlistEntry> builder)
    {
        builder.ToTable("EventWaitlistEntries", "events");

        builder.HasKey(w => w.Id);
        builder.Property(w => w.Id).ValueGeneratedNever();

        builder.HasIndex(w => new { w.EventId, w.UserId })
            .IsUnique();
    }
}

public class EventCommentConfiguration : IEntityTypeConfiguration<EventComment>
{
    public void Configure(EntityTypeBuilder<EventComment> builder)
    {
        builder.ToTable("EventComments", "events");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.Content)
            .IsRequired()
            .HasMaxLength(1000);
    }
}

public class EventReviewConfiguration : IEntityTypeConfiguration<EventReview>
{
    public void Configure(EntityTypeBuilder<EventReview> builder)
    {
        builder.ToTable("EventReviews", "events");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.Comment)
            .HasMaxLength(1000);

        builder.HasIndex(r => new { r.EventId, r.UserId })
            .IsUnique();
    }
}