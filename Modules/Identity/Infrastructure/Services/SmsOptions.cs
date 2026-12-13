namespace Modules.Identity.Infrastructure.Services;

public sealed class SmsOptions
{
    public const string SectionName = "Sms";

    /// <summary>
    /// Sağlayıcı adı: "Mock" (varsayılan), "Netgsm" veya "Twilio"
    /// </summary>
    public string Provider { get; set; } = "Mock";

    /// <summary>
    /// Mock modunda test kolaylığı için sabit OTP kodu (boşsa rastgele 5 haneli kod üretilir).
    /// </summary>
    public string? DevFixedCode { get; set; } = "12345";

    public NetgsmOptions Netgsm { get; set; } = new();
    public TwilioOptions Twilio { get; set; } = new();
}

public sealed class NetgsmOptions
{
    public string ApiUrl { get; set; } = "https://api.netgsm.com.tr/sms/send/get";
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string Header { get; set; } = string.Empty;
}

public sealed class TwilioOptions
{
    public string AccountSid { get; set; } = string.Empty;
    public string AuthToken { get; set; } = string.Empty;
    public string FromNumber { get; set; } = string.Empty;
}
