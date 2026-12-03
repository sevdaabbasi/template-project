using System.IO;
using System.Text.Json;
using BuildingBlocks.Domain.Exceptions;
using BuildingBlocks.Infrastructure.Exceptions;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using static BuildingBlocks.Infrastructure.Exceptions.GlobalExceptionHandler;

namespace BuildingBlocks.Tests;

[TestFixture]
public class GlobalExceptionHandlerTests
{
    private GlobalExceptionHandler _handler;

    [SetUp]
    public void SetUp()
    {
        _handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance);
    }

    private static (DefaultHttpContext context, MemoryStream body) CreateHttpContext()
    {
        var context = new DefaultHttpContext();
        var stream = new MemoryStream();
        context.Response.Body = stream;
        context.Request.Path = "/api/test";
        return (context, stream);
    }

    private static async Task<T> ReadResponseAsync<T>(MemoryStream stream)
    {
        stream.Seek(0, SeekOrigin.Begin);
        var json = await new StreamReader(stream).ReadToEndAsync();
        return JsonSerializer.Deserialize<T>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    [Test]
    public async Task TryHandleAsync_FluentValidationException_Returns400WithValidationProblemDetails()
    {
        // Arrange
        var (context, stream) = CreateHttpContext();
        var failures = new List<ValidationFailure>
        {
            new("Email", "E-posta adresi zorunludur."),
            new("FirstName", "Ad zorunludur.")
        };
        var exception = new FluentValidation.ValidationException(failures);

        // Act
        var result = await _handler.TryHandleAsync(context, exception, CancellationToken.None);

        // Assert
        Assert.That(result, Is.True);
        Assert.That(context.Response.StatusCode, Is.EqualTo(StatusCodes.Status400BadRequest));

        var problem = await ReadResponseAsync<ValidationProblemDetails>(stream);
        Assert.That(problem.Status, Is.EqualTo(400));
        Assert.That(problem.Title, Is.EqualTo("Doğrulama Hatası"));
        Assert.That(problem.Errors, Contains.Key("Email"));
        Assert.That(problem.Errors["Email"], Contains.Item("E-posta adresi zorunludur."));
        Assert.That(problem.Errors, Contains.Key("FirstName"));
    }

    [Test]
    public async Task TryHandleAsync_DomainValidationException_Returns400WithValidationProblemDetails()
    {
        // Arrange
        var (context, stream) = CreateHttpContext();
        var exception = new BuildingBlocks.Domain.Exceptions.ValidationException("SMS doğrulama kodu geçersiz.");

        // Act
        var result = await _handler.TryHandleAsync(context, exception, CancellationToken.None);

        // Assert
        Assert.That(result, Is.True);
        Assert.That(context.Response.StatusCode, Is.EqualTo(StatusCodes.Status400BadRequest));

        var problem = await ReadResponseAsync<ValidationProblemDetails>(stream);
        Assert.That(problem.Status, Is.EqualTo(400));
        Assert.That(problem.Title, Is.EqualTo("Doğrulama Hatası"));
        Assert.That(problem.Detail, Is.EqualTo("SMS doğrulama kodu geçersiz."));
    }

    [Test]
    public async Task TryHandleAsync_NotFoundException_Returns404()
    {
        // Arrange
        var (context, stream) = CreateHttpContext();
        var exception = new NotFoundException("Kullanıcı bulunamadı.");

        // Act
        var result = await _handler.TryHandleAsync(context, exception, CancellationToken.None);

        // Assert
        Assert.That(result, Is.True);
        Assert.That(context.Response.StatusCode, Is.EqualTo(StatusCodes.Status404NotFound));

        var problem = await ReadResponseAsync<ProblemDetails>(stream);
        Assert.That(problem.Status, Is.EqualTo(404));
        Assert.That(problem.Title, Is.EqualTo("Bulunamadı"));
        Assert.That(problem.Detail, Is.EqualTo("Kullanıcı bulunamadı."));
    }

    [Test]
    public async Task TryHandleAsync_AlreadyExistsException_Returns409Conflict()
    {
        // Arrange
        var (context, stream) = CreateHttpContext();
        var exception = new AlreadyExistsException("Bu telefon numarası zaten kayıtlı.");

        // Act
        var result = await _handler.TryHandleAsync(context, exception, CancellationToken.None);

        // Assert
        Assert.That(result, Is.True);
        Assert.That(context.Response.StatusCode, Is.EqualTo(StatusCodes.Status409Conflict));

        var problem = await ReadResponseAsync<ProblemDetails>(stream);
        Assert.That(problem.Status, Is.EqualTo(409));
        Assert.That(problem.Title, Is.EqualTo("Zaten Mevcut"));
    }

    [Test]
    public async Task TryHandleAsync_InvalidCredentialsException_Returns401Unauthorized()
    {
        // Arrange
        var (context, stream) = CreateHttpContext();
        var exception = new InvalidCredentialsException("Geçersiz e-posta veya şifre.");

        // Act
        var result = await _handler.TryHandleAsync(context, exception, CancellationToken.None);

        // Assert
        Assert.That(result, Is.True);
        Assert.That(context.Response.StatusCode, Is.EqualTo(StatusCodes.Status401Unauthorized));

        var problem = await ReadResponseAsync<ProblemDetails>(stream);
        Assert.That(problem.Status, Is.EqualTo(401));
        Assert.That(problem.Title, Is.EqualTo("Yetkisiz Erişim"));
    }

    [Test]
    public async Task TryHandleAsync_AccountLockedException_Returns423Locked()
    {
        // Arrange
        var (context, stream) = CreateHttpContext();
        var exception = new AccountLockedException(DateTime.UtcNow.AddMinutes(15));

        // Act
        var result = await _handler.TryHandleAsync(context, exception, CancellationToken.None);

        // Assert
        Assert.That(result, Is.True);
        Assert.That(context.Response.StatusCode, Is.EqualTo(StatusCodes.Status423Locked));

        var problem = await ReadResponseAsync<ProblemDetails>(stream);
        Assert.That(problem.Status, Is.EqualTo(423));
        Assert.That(problem.Title, Is.EqualTo("Hesap Kilitli"));
    }

    [Test]
    public async Task TryHandleAsync_InvalidOperationException_Returns400BadRequest()
    {
        // Arrange
        var (context, stream) = CreateHttpContext();
        var exception = new InvalidOperationException("Kendinizi takip edemezsiniz.");

        // Act
        var result = await _handler.TryHandleAsync(context, exception, CancellationToken.None);

        // Assert
        Assert.That(result, Is.True);
        Assert.That(context.Response.StatusCode, Is.EqualTo(StatusCodes.Status400BadRequest));

        var problem = await ReadResponseAsync<ProblemDetails>(stream);
        Assert.That(problem.Status, Is.EqualTo(400));
        Assert.That(problem.Title, Is.EqualTo("Geçersiz İşlem"));
    }

    [Test]
    public async Task TryHandleAsync_UnhandledException_Returns500InternalServerError()
    {
        // Arrange
        var (context, stream) = CreateHttpContext();
        var exception = new Exception("Beklenmedik bir hata");

        // Act
        var result = await _handler.TryHandleAsync(context, exception, CancellationToken.None);

        // Assert
        Assert.That(result, Is.True);
        Assert.That(context.Response.StatusCode, Is.EqualTo(StatusCodes.Status500InternalServerError));

        var problem = await ReadResponseAsync<ProblemDetails>(stream);
        Assert.That(problem.Status, Is.EqualTo(500));
        Assert.That(problem.Title, Is.EqualTo("Sunucu Hatası"));
    }
}
