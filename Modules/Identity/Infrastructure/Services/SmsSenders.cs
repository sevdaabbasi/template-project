using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Modules.Identity.Application.Abstractions;

namespace Modules.Identity.Infrastructure.Services;

public sealed class MockSmsSender : ISmsSender
{
    private readonly ILogger<MockSmsSender> _logger;

    public MockSmsSender(ILogger<MockSmsSender> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(string phoneNumber, string message, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("[MOCK SMS] Tel: {Phone} | Mesaj: {Message}", phoneNumber, message);
        return Task.CompletedTask;
    }
}

public sealed class NetgsmSmsSender : ISmsSender
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly NetgsmOptions _options;

    public NetgsmSmsSender(IHttpClientFactory httpClientFactory, IOptions<SmsOptions> options)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value.Netgsm;
    }

    public async Task SendAsync(string phoneNumber, string message, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.Username) || string.IsNullOrWhiteSpace(_options.Password))
            throw new InvalidOperationException("Netgsm SMS kimlik bilgileri yapılandırılmamış.");

        var client = _httpClientFactory.CreateClient();
        var formContent = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["usercode"] = _options.Username,
            ["password"] = _options.Password,
            ["gsmno"] = phoneNumber.TrimStart('+'),
            ["message"] = message,
            ["msgheader"] = _options.Header
        });

        using var response = await client.PostAsync(_options.ApiUrl, formContent, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode || (!body.StartsWith("00") && !body.StartsWith("01") && !body.StartsWith("02")))
            throw new InvalidOperationException($"Netgsm SMS gönderimi başarısız: {body}");
    }
}

public sealed class TwilioSmsSender : ISmsSender
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly TwilioOptions _options;

    public TwilioSmsSender(IHttpClientFactory httpClientFactory, IOptions<SmsOptions> options)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value.Twilio;
    }

    public async Task SendAsync(string phoneNumber, string message, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.AccountSid) || string.IsNullOrWhiteSpace(_options.AuthToken))
            throw new InvalidOperationException("Twilio SMS kimlik bilgileri yapılandırılmamış.");

        var url = $"https://api.twilio.com/2010-04-01/Accounts/{Uri.EscapeDataString(_options.AccountSid)}/Messages.json";
        var client = _httpClientFactory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["To"] = phoneNumber,
                ["From"] = _options.FromNumber,
                ["Body"] = message
            })
        };

        var authBytes = Encoding.ASCII.GetBytes($"{_options.AccountSid}:{_options.AuthToken}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(authBytes));

        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new InvalidOperationException($"Twilio SMS gönderimi başarısız: {body}");
        }
    }
}
