using FluentValidation.TestHelper;
using Modules.Events.Application.Features.Events;
using Modules.Events.Domain.Entities;
using NUnit.Framework;

namespace Modules.Events.Tests;

[TestFixture]
public class EventFeaturesTests
{
    [Test]
    public void UpdateDetails_ValidCapacity_UpdatesEvent()
    {
        var organizerId = Guid.NewGuid();
        var ev = Event.Create(organizerId, "İlk Başlık", DateTime.UtcNow.AddDays(5), "https://maps.google.com", capacity: 10);
        ev.AddParticipant(Guid.NewGuid());

        ev.UpdateDetails("Güncel Başlık", DateTime.UtcNow.AddDays(6), "https://maps.google.com/new", "Yeni Yer", 34, 1, 5, false, null, null, null);

        Assert.That(ev.Title, Is.EqualTo("Güncel Başlık"));
        Assert.That(ev.Capacity, Is.EqualTo(5));
        Assert.That(ev.UpdatedAt, Is.Not.Null);
    }

    [Test]
    public void UpdateDetails_CapacityBelowParticipants_ThrowsInvalidOperationException()
    {
        var ev = Event.Create(Guid.NewGuid(), "Başlık", DateTime.UtcNow.AddDays(5), "https://maps.google.com", capacity: 5);
        ev.AddParticipant(Guid.NewGuid());
        ev.AddParticipant(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() =>
            ev.UpdateDetails("Başlık", DateTime.UtcNow.AddDays(5), "https://maps.google.com", null, null, null, 1, false, null, null, null));
    }

    [Test]
    public void Waitlist_LeaveEvent_AutoPromotesEarliestWaitlistUser()
    {
        var ev = Event.Create(Guid.NewGuid(), "Kamp", DateTime.UtcNow.AddDays(3), "https://maps.google.com", capacity: 1);
        var user1 = Guid.NewGuid();
        var user2 = Guid.NewGuid();
        var user3 = Guid.NewGuid();

        ev.AddParticipant(user1);
        ev.AddToWaitlist(user2);
        ev.AddToWaitlist(user3);

        var promoted = ev.RemoveParticipantAndPromoteNext(user1);

        Assert.That(promoted, Is.EqualTo(user2));
        Assert.That(ev.Participants.Any(p => p.UserId == user2), Is.True);
        Assert.That(ev.WaitlistEntries.Any(w => w.UserId == user2), Is.False);
        Assert.That(ev.WaitlistEntries.Any(w => w.UserId == user3), Is.True);
    }

    [Test]
    public void Comments_AddReplyAndSoftDelete_WorksProperly()
    {
        var ev = Event.Create(Guid.NewGuid(), "Yürüyüş", DateTime.UtcNow.AddDays(2), "https://maps.google.com");
        var userId = Guid.NewGuid();

        var parent = ev.AddComment(userId, "Buluşma noktası neresi?");
        var reply = ev.AddComment(ev.OrganizerId, "Ana kapı önü.", parent.Id);
        parent.SoftDelete();

        Assert.That(parent.IsDeleted, Is.True);
        Assert.That(reply.ParentCommentId, Is.EqualTo(parent.Id));
    }

    [Test]
    public void Reviews_PastEventParticipant_CanReviewOnce()
    {
        var organizerId = Guid.NewGuid();
        var participantId = Guid.NewGuid();
        var ev = Event.Create(organizerId, "Geçmiş Etkinlik", DateTime.UtcNow.AddHours(-3), "https://maps.google.com");
        ev.AddParticipant(participantId);

        var review = ev.AddReview(participantId, 5, "Harika organizasyon!");

        Assert.That(review.Rating, Is.EqualTo(5));
        Assert.Throws<InvalidOperationException>(() => ev.AddReview(participantId, 4, "Tekrar"));
        Assert.Throws<InvalidOperationException>(() => ev.AddReview(organizerId, 5, "Kendi etkinliğim"));
    }

    [Test]
    public void CheckIn_ValidCodeAndDistance_ChecksInParticipant()
    {
        var ev = Event.Create(
            Guid.NewGuid(),
            "Check-in Test",
            DateTime.UtcNow.AddHours(1),
            "https://maps.google.com",
            latitude: 41.0082,
            longitude: 28.9784);
        var userId = Guid.NewGuid();
        ev.AddParticipant(userId);
        var code = ev.GenerateCheckInCode();

        Assert.Throws<InvalidOperationException>(() => ev.CheckInParticipant(userId, "WRONGCODE"));
        Assert.Throws<InvalidOperationException>(() => ev.CheckInParticipant(userId, code, 39.9334, 32.8597)); // Ankara (~350km)

        var participant = ev.CheckInParticipant(userId, code, 41.0085, 28.9786);
        Assert.That(participant.CheckedInAt, Is.Not.Null);
    }

    [Test]
    public void Validators_InvalidInputs_HaveValidationErrors()
    {
        var reviewValidator = new AddEventReviewCommandValidator();
        reviewValidator.TestValidate(new AddEventReviewCommand(Guid.NewGuid(), Guid.NewGuid(), 6))
            .ShouldHaveValidationErrorFor(x => x.Rating);

        var commentValidator = new AddEventCommentCommandValidator();
        commentValidator.TestValidate(new AddEventCommentCommand(Guid.NewGuid(), Guid.NewGuid(), ""))
            .ShouldHaveValidationErrorFor(x => x.Content);

        var checkInValidator = new CheckInEventCommandValidator();
        checkInValidator.TestValidate(new CheckInEventCommand(Guid.NewGuid(), Guid.NewGuid(), "", 95, 200))
            .ShouldHaveValidationErrorFor(x => x.CheckInCode);
    }
}
