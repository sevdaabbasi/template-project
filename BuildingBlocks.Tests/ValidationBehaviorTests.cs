using BuildingBlocks.Application.Abstractions;
using BuildingBlocks.Application.Behaviors;
using FluentValidation;
using MediatR;
using NUnit.Framework;

namespace BuildingBlocks.Tests;

[TestFixture]
public class ValidationBehaviorTests
{
    public record TestCommand(string Name) : ICommand<string>;

    public class TestCommandValidator : AbstractValidator<TestCommand>
    {
        public TestCommandValidator()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage("İsim boş olamaz.");
        }
    }

    [Test]
    public void Handle_InvalidRequest_ThrowsFluentValidationException()
    {
        // Arrange
        var validators = new List<IValidator<TestCommand>> { new TestCommandValidator() };
        var behavior = new ValidationBehavior<TestCommand, string>(validators);
        var command = new TestCommand("");

        // Act & Assert
        var ex = Assert.ThrowsAsync<FluentValidation.ValidationException>(async () =>
        {
            await behavior.Handle(command, _ => Task.FromResult("ok"), CancellationToken.None);
        });

        Assert.That(ex!.Errors.Any(e => e.PropertyName == "Name" && e.ErrorMessage == "İsim boş olamaz."), Is.True);
    }

    [Test]
    public async Task Handle_ValidRequest_PassesThrough()
    {
        // Arrange
        var validators = new List<IValidator<TestCommand>> { new TestCommandValidator() };
        var behavior = new ValidationBehavior<TestCommand, string>(validators);
        var command = new TestCommand("Test");

        // Act
        var result = await behavior.Handle(command, _ => Task.FromResult("success"), CancellationToken.None);

        // Assert
        Assert.That(result, Is.EqualTo("success"));
    }
}
