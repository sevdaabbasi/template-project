using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BuildingBlocks.Infrastructure.Firebase;

public interface IFirestoreRestClient
{
    string CurrentEnvironment { get; }
    string FormatUid(Guid userId);
    Task PatchDocumentAsync(string relativeDocumentPath, IDictionary<string, object?> fields, CancellationToken cancellationToken = default);
    Task DeleteDocumentAsync(string relativeDocumentPath, CancellationToken cancellationToken = default);
}

public sealed class FirestoreRestClient : IFirestoreRestClient
{
    private const string DatastoreScope = "https://www.googleapis.com/auth/datastore";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IHostEnvironment _hostEnvironment;
    private readonly FirebaseOptions _firebaseOptions;
    private readonly ILogger<FirestoreRestClient> _logger;

    public FirestoreRestClient(
        IHttpClientFactory httpClientFactory,
        IHostEnvironment hostEnvironment,
        IOptions<FirebaseOptions> firebaseOptions,
        ILogger<FirestoreRestClient> logger)
    {
        _httpClientFactory = httpClientFactory;
        _hostEnvironment = hostEnvironment;
        _firebaseOptions = firebaseOptions.Value;
        _logger = logger;
    }

    public string CurrentEnvironment =>
        FirebaseEnvironmentHelper.ResolveEnvironment(_hostEnvironment, _firebaseOptions.Environment);

    public string FormatUid(Guid userId) =>
        FirebaseEnvironmentHelper.FormatUid(userId, CurrentEnvironment);

    public async Task PatchDocumentAsync(
        string relativeDocumentPath,
        IDictionary<string, object?> fields,
        CancellationToken cancellationToken = default)
    {
        var context = await TryGetAuthContextAsync(cancellationToken);
        if (context is null) return;

        var (projectId, accessToken) = context.Value;
        var maskQuery = string.Join("&", fields.Keys.Select(k => $"updateMask.fieldPaths={Uri.EscapeDataString(k)}"));
        var url = $"https://firestore.googleapis.com/v1/projects/{Uri.EscapeDataString(projectId)}/databases/(default)/documents/{relativeDocumentPath}?{maskQuery}";

        var firestoreFields = fields.ToDictionary(kvp => kvp.Key, kvp => ToFirestoreValue(kvp.Value));
        var payload = new { fields = firestoreFields };

        var client = _httpClientFactory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Patch, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError(
                "Firestore PATCH başarısız oldu. Path: {Path}, Status: {Status}, Body: {Body}",
                relativeDocumentPath,
                response.StatusCode,
                body);
        }
    }

    public async Task DeleteDocumentAsync(string relativeDocumentPath, CancellationToken cancellationToken = default)
    {
        var context = await TryGetAuthContextAsync(cancellationToken);
        if (context is null) return;

        var (projectId, accessToken) = context.Value;
        var url = $"https://firestore.googleapis.com/v1/projects/{Uri.EscapeDataString(projectId)}/databases/(default)/documents/{relativeDocumentPath}";

        var client = _httpClientFactory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Delete, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode && response.StatusCode != System.Net.HttpStatusCode.NotFound)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError(
                "Firestore DELETE başarısız oldu. Path: {Path}, Status: {Status}, Body: {Body}",
                relativeDocumentPath,
                response.StatusCode,
                body);
        }
    }

    private async Task<(string ProjectId, string AccessToken)?> TryGetAuthContextAsync(CancellationToken cancellationToken)
    {
        var app = FirebaseApp.DefaultInstance;
        if (app is null)
        {
            _logger.LogWarning("Firebase başlatılmadığı için Firestore işlemi atlandı.");
            return null;
        }

        var projectId = !string.IsNullOrWhiteSpace(app.Options.ProjectId)
            ? app.Options.ProjectId
            : _firebaseOptions.ProjectId;

        if (string.IsNullOrWhiteSpace(projectId))
        {
            _logger.LogWarning("Firebase ProjectId bulunamadığı için Firestore işlemi atlandı.");
            return null;
        }

        var scopedCredential = app.Options.Credential.CreateScoped(DatastoreScope);
        var accessToken = await ((ITokenAccess)scopedCredential).GetAccessTokenForRequestAsync(cancellationToken: cancellationToken);
        return (projectId, accessToken);
    }

    private static object ToFirestoreValue(object? value) => value switch
    {
        null => new { nullValue = (string?)null },
        bool b => new { booleanValue = b },
        int i => new { integerValue = i.ToString() },
        long l => new { integerValue = l.ToString() },
        DateTime dt => new { timestampValue = dt.ToUniversalTime().ToString("O") },
        _ => new { stringValue = value.ToString() ?? string.Empty }
    };
}
