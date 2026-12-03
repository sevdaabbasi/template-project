using FluentValidation.TestHelper;
using Modules.Events.Application.DTOs;
using Modules.Events.Application.Features.Events;
using NUnit.Framework;

namespace Modules.Events.Tests;

[TestFixture]
public class EventValidationTests
{
    private CreateEventCommandValidator _createEventValidator;
    private CancelEventCommandValidator _cancelEventValidator;
    private JoinEventCommandValidator _joinEventValidator;
    private PreviewAnnouncementQueryValidator _previewValidator;

    [SetUp]
    public void SetUp()
    {
        _createEventValidator = new CreateEventCommandValidator();
        _cancelEventValidator = new CancelEventCommandValidator();
        _joinEventValidator = new JoinEventCommandValidator();
        _previewValidator = new PreviewAnnouncementQueryValidator();
    }

    [Test]
    public void CreateEvent_EmptyTitle_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CreateEventCommand(
            OrganizerId: Guid.NewGuid(),
            Title: "",
            EventDate: DateTime.UtcNow.AddDays(2),
            LocationUrl: "https://maps.google.com"
        );

        // Act
        var result = _createEventValidator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Title);
    }

    [Test]
    public void CreateEvent_PastDate_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CreateEventCommand(
            OrganizerId: Guid.NewGuid(),
            Title: "Haftasonu Yürüyüşü",
            EventDate: DateTime.UtcNow.AddDays(-1),
            LocationUrl: "https://maps.google.com"
        );

        // Act
        var result = _createEventValidator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.EventDate);
    }

    [Test]
    public void CreateEvent_PaidWithoutPrice_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CreateEventCommand(
            OrganizerId: Guid.NewGuid(),
            Title: "Ücretli Kamp",
            EventDate: DateTime.UtcNow.AddDays(3),
            LocationUrl: "https://maps.google.com",
            IsPaid: true,
            Price: null
        );

        // Act
        var result = _createEventValidator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Price);
    }

    [Test]
    public void CancelEvent_EmptyReason_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CancelEventCommand(Guid.NewGuid(), Guid.NewGuid(), "");

        // Act
        var result = _cancelEventValidator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Reason);
    }

    [Test]
    public void JoinEvent_EmptyGuid_ShouldHaveValidationError()
    {
        // Arrange
        var command = new JoinEventCommand(Guid.Empty, Guid.NewGuid());

        // Act
        var result = _joinEventValidator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.EventId);
    }

    [Test]
    public void PreviewAnnouncement_EmptyTitle_ShouldHaveValidationError()
    {
        // Arrange
        var query = new PreviewAnnouncementQuery(
            Title: "",
            EventDate: DateTime.UtcNow.AddDays(1)
        );

        // Act
        var result = _previewValidator.TestValidate(query);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Title);
    }
}
