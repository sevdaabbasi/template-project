using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using BuildingBlocks.Domain.Exceptions;
using FluentValidation;

namespace BuildingBlocks.Infrastructure.Exceptions;

public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // Hatayı logluyoruz
        _logger.LogError(exception, "Hata yakalandı: {Message}", exception.Message);

        ProblemDetails problemDetails;
        int statusCode;

        if (exception is FluentValidation.ValidationException fluentEx)
        {
            statusCode = StatusCodes.Status400BadRequest;
            var validationProblemDetails = new ValidationProblemDetails(
                fluentEx.Errors
                    .GroupBy(e => e.PropertyName, e => e.ErrorMessage)
                    .ToDictionary(g => g.Key, g => g.ToArray()))
            {
                Status = statusCode,
                Title = "Doğrulama Hatası",
                Detail = "Bir veya daha fazla doğrulama hatası meydana geldi.",
                Instance = httpContext.Request.Path
            };
            problemDetails = validationProblemDetails;
        }
        else if (exception is BuildingBlocks.Domain.Exceptions.ValidationException domainValEx)
        {
            statusCode = StatusCodes.Status400BadRequest;
            var validationProblemDetails = new ValidationProblemDetails(
                domainValEx.Errors != null && domainValEx.Errors.Count > 0
                    ? domainValEx.Errors
                    : new Dictionary<string, string[]> { { "General", [domainValEx.Message] } })
            {
                Status = statusCode,
                Title = "Doğrulama Hatası",
                Detail = domainValEx.Message,
                Instance = httpContext.Request.Path
            };
            problemDetails = validationProblemDetails;
        }
        else
        {
            var (code, title, detail) = exception switch
            {
                InvalidCredentialsException ex => (StatusCodes.Status401Unauthorized, "Yetkisiz Erişim", ex.Message),
                UnauthorizedAccessException ex => (StatusCodes.Status401Unauthorized, "Yetkisiz Erişim", ex.Message),
                AccountLockedException ex => (StatusCodes.Status423Locked, "Hesap Kilitli", ex.Message),
                NotFoundException ex => (StatusCodes.Status404NotFound, "Bulunamadı", ex.Message),
                AlreadyExistsException ex => (StatusCodes.Status409Conflict, "Zaten Mevcut", ex.Message),
                InvalidOperationException ex => (StatusCodes.Status400BadRequest, "Geçersiz İşlem", ex.Message),
                ArgumentException ex => (StatusCodes.Status400BadRequest, "Geçersiz Parametre", ex.Message),
                _ => (StatusCodes.Status500InternalServerError, "Sunucu Hatası", "Beklenmeyen bir sunucu hatası oluştu.")
            };

            statusCode = code;
            problemDetails = new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Detail = detail,
                Instance = httpContext.Request.Path
            };
        }

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(problemDetails, problemDetails.GetType(), cancellationToken: cancellationToken);

        return true;
    }

    public class InvalidCredentialsException : Exception
    {
        public InvalidCredentialsException(string message = "Geçersiz e-posta veya şifre.") : base(message) { }
    }

    public class AccountLockedException : Exception
    {
        public AccountLockedException(DateTime? lockEndDate) 
            : base($"Çok fazla hatalı deneme. Hesabınız şu tarihe kadar kilitlendi: {lockEndDate?.ToLocalTime()}") { }
    }
}
