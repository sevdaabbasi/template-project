using FluentValidation.TestHelper;
using Modules.Identity.Application.Features.Auth;
using Modules.Identity.Application.Features.Users;
using Modules.Identity.Domain.Enums;
using NUnit.Framework;

namespace Modules.Identity.Tests;

[TestFixture]
public class AuthValidationTests
{
    private RequestRegisterOtpCommandValidator _registerValidator;
    private ConfirmRegisterCommandValidator _confirmRegisterValidator;
    private RequestLoginOtpCommandValidator _requestLoginOtpValidator;
    private LoginCommandValidator _loginValidator;
    private RefreshTokenCommandValidator _refreshTokenValidator;
    private LogoutCommandValidator _logoutValidator;

    [SetUp]
    public void SetUp()
    {
        _registerValidator = new RequestRegisterOtpCommandValidator();
        _confirmRegisterValidator = new ConfirmRegisterCommandValidator();
        _requestLoginOtpValidator = new RequestLoginOtpCommandValidator();
        _loginValidator = new LoginCommandValidator();
        _refreshTokenValidator = new RefreshTokenCommandValidator();
        _logoutValidator = new LogoutCommandValidator();
    }

    [Test]
    public void RequestRegisterOtp_EmptyEmail_ShouldHaveValidationError()
    {
        // Arrange
        var command = new RequestRegisterOtpCommand(
            FirstName: "Ahmet",
            LastName: "Yılmaz",
            PhoneNumber: "05551234567",
            Email: "", // Boş e-posta
            DateOfBirth: new DateOnly(1995, 1, 1),
            Gender: Gender.Male
        );

        // Act
        var result = _registerValidator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Email)
              .WithErrorMessage("E-posta adresi zorunludur.");
    }

    [Test]
    public void RequestRegisterOtp_InvalidEmailFormat_ShouldHaveValidationError()
    {
        // Arrange
        var command = new RequestRegisterOtpCommand(
            FirstName: "Ahmet",
            LastName: "Yılmaz",
            PhoneNumber: "05551234567",
            Email: "gecersiz-posta",
            DateOfBirth: new DateOnly(1995, 1, 1),
            Gender: Gender.Male
        );

        // Act
        var result = _registerValidator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Email)
              .WithErrorMessage("Geçerli bir e-posta adresi giriniz.");
    }

    [Test]
    public void RequestRegisterOtp_FutureDateOfBirth_ShouldHaveValidationError()
    {
        // Arrange
        var command = new RequestRegisterOtpCommand(
            FirstName: "Ahmet",
            LastName: "Yılmaz",
            PhoneNumber: "05551234567",
            Email: "ahmet@example.com",
            DateOfBirth: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
            Gender: Gender.Male
        );

        // Act
        var result = _registerValidator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.DateOfBirth)
              .WithErrorMessage("Doğum tarihi gelecekte olamaz.");
    }

    [Test]
    public void RequestRegisterOtp_ValidCommand_ShouldNotHaveAnyErrors()
    {
        // Arrange
        var command = new RequestRegisterOtpCommand(
            FirstName: "Ahmet",
            LastName: "Yılmaz",
            PhoneNumber: "05551234567",
            Email: "ahmet@example.com",
            DateOfBirth: new DateOnly(1995, 1, 1),
            Gender: Gender.Male
        );

        // Act
        var result = _registerValidator.TestValidate(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [TestCase("")]
    [TestCase("123")]
    [TestCase("abcde")]
    [TestCase("123456")]
    public void ConfirmRegister_InvalidOtpCode_ShouldHaveValidationError(string code)
    {
        // Arrange
        var command = new ConfirmRegisterCommand("05551234567", code);

        // Act
        var result = _confirmRegisterValidator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Code);
    }

    [Test]
    public void ConfirmRegister_ValidCode_ShouldNotHaveErrors()
    {
        // Arrange
        var command = new ConfirmRegisterCommand("05551234567", "12345");

        // Act
        var result = _confirmRegisterValidator.TestValidate(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void CreateFirebaseCustomToken_EmptyUserId_ShouldHaveValidationError()
    {
        var validator = new CreateFirebaseCustomTokenCommandValidator();
        var result = validator.TestValidate(new CreateFirebaseCustomTokenCommand(Guid.Empty));
        result.ShouldHaveValidationErrorFor(x => x.UserId);
    }

    [Test]
    public void CreateFirebaseCustomToken_ValidUserId_ShouldNotHaveErrors()
    {
        var validator = new CreateFirebaseCustomTokenCommandValidator();
        var result = validator.TestValidate(new CreateFirebaseCustomTokenCommand(Guid.NewGuid()));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void RefreshToken_EmptyTokens_ShouldHaveValidationErrors()
    {
        // Arrange
        var command = new RefreshTokenCommand("", "");

        // Act
        var result = _refreshTokenValidator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.AccessToken);
        result.ShouldHaveValidationErrorFor(x => x.RefreshToken);
    }

    [Test]
    public void Logout_BothTokensEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = new LogoutCommand(Guid.NewGuid(), "", "");

        // Act
        var result = _logoutValidator.TestValidate(command);

        // Assert
        Assert.That(result.IsValid, Is.False);
    }

    [Test]
    public void BlockUser_SameUserId_ShouldHaveValidationError()
    {
        var userId = Guid.NewGuid();
        var validator = new BlockUserCommandValidator();
        var result = validator.TestValidate(new BlockUserCommand(userId, userId));
        Assert.That(result.IsValid, Is.False);
    }

    [Test]
    public void ReportUser_EmptyReason_ShouldHaveValidationError()
    {
        var validator = new ReportUserCommandValidator();
        var result = validator.TestValidate(new ReportUserCommand(Guid.NewGuid(), Guid.NewGuid(), ""));
        result.ShouldHaveValidationErrorFor(x => x.Reason);
    }

    [Test]
    public void ReviewUserReport_PendingStatus_ShouldHaveValidationError()
    {
        var validator = new Modules.Identity.Application.Features.Admin.ReviewUserReportCommandValidator();
        var result = validator.TestValidate(
            new Modules.Identity.Application.Features.Admin.ReviewUserReportCommand(Guid.NewGuid(), Guid.NewGuid(), ReportStatus.Pending));
        result.ShouldHaveValidationErrorFor(x => x.Status);
    }

    [Test]
    public void FollowUser_SameUserId_ShouldHaveValidationError()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var command = new FollowUserCommand(userId, userId);
        var validator = new FollowUserCommandValidator();

        // Act
        var result = validator.TestValidate(command);

        // Assert
        Assert.That(result.IsValid, Is.False);
    }

    [Test]
    public void CompleteOnboarding_EmptyInterests_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CompleteOnboardingCommand(Guid.NewGuid(), 34, new List<int>());
        var validator = new CompleteOnboardingCommandValidator();

        // Act
        var result = validator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.InterestIds);
    }
}
