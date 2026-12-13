using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Modules.Identity.Application.Abstractions;
using Modules.Identity.Domain.Entities;

namespace Modules.Identity.Infrastructure.Services;

public class SmsOtpService : ISmsOtpService
{
    private readonly IIdentityDbContext _context;
    private readonly ISmsSender _smsSender;
    private readonly SmsOptions _smsOptions;

    public SmsOtpService(
        IIdentityDbContext context,
        ISmsSender smsSender,
        IOptions<SmsOptions> smsOptions)
    {
        _context = context;
        _smsSender = smsSender;
        _smsOptions = smsOptions.Value;
    }

    private bool IsMockProvider =>
        string.Equals(_smsOptions.Provider, "Mock", StringComparison.OrdinalIgnoreCase);

    public async Task<string> SendOtpAsync(string phoneNumber, string purpose, CancellationToken cancellationToken = default)
    {
        var code = IsMockProvider && !string.IsNullOrWhiteSpace(_smsOptions.DevFixedCode)
            ? _smsOptions.DevFixedCode.Trim()
            : RandomNumberGenerator.GetInt32(10000, 100000).ToString();

        var existingOtps = await _context.SmsOtpVerifications
            .Where(s => s.PhoneNumber == phoneNumber && s.Purpose == purpose && !s.IsVerified)
            .ToListAsync(cancellationToken);

        foreach (var old in existingOtps)
            old.MarkExpired();

        var otpRecord = new SmsOtpVerification(phoneNumber, code, purpose, TimeSpan.FromMinutes(5));
        await _context.SmsOtpVerifications.AddAsync(otpRecord, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        var message = $"CS Mobil doğrulama kodunuz: {code}. Kod 5 dakika geçerlidir.";
        await _smsSender.SendAsync(phoneNumber, message, cancellationToken);

        return code;
    }

    public async Task<bool> VerifyOtpAsync(string phoneNumber, string code, string purpose, CancellationToken cancellationToken = default)
    {
        if (IsMockProvider &&
            !string.IsNullOrWhiteSpace(_smsOptions.DevFixedCode) &&
            string.Equals(code, _smsOptions.DevFixedCode.Trim(), StringComparison.Ordinal))
        {
            return true;
        }

        var otpRecord = await _context.SmsOtpVerifications
            .Where(s => s.PhoneNumber == phoneNumber && s.Purpose == purpose && !s.IsVerified)
            .OrderByDescending(s => s.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (otpRecord is null)
            return false;

        var isValid = otpRecord.Verify(code);
        if (isValid)
            await _context.SaveChangesAsync(cancellationToken);

        return isValid;
    }
}
