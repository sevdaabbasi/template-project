using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using BuildingBlocks.Infrastructure.Firebase;
using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Modules.Identity.Application.Abstractions;
using Modules.Identity.Domain.Entities;

namespace Modules.Identity.Infrastructure.Services;

public sealed class FirestoreChatUserSyncService : IFirestoreChatUserSyncService
{
    private const string DatastoreScope = "https://www.googleapis.com/auth/datastore";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IHostEnvironment _hostEnvironment;
    private readonly FirebaseOptions _firebaseOptions;
    private readonly ILogger<FirestoreChatUserSyncService> _logger;

    public FirestoreChatUserSyncService(
        IHttpClientFactory httpClientFactory,
        IHostEnvironment hostEnvironment,
        IOptions<FirebaseOptions> firebaseOptions,
        ILogger<FirestoreChatUserSyncService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _hostEnvironment = hostEnvironment;
        _firebaseOptions = firebaseOptions.Value;
        _logger = logger;
    }

    public async Task SyncUserStatusAsync(User user, bool isActive, CancellationToken cancellationToken = default)
    {
        var app = FirebaseApp.DefaultInstance;
        if (app is null)
        {
            _logger.LogWarning("Firebase başlatılmadığı için chatUsers senkronizasyonu atlandı. UserId: {UserId}", user.Id);
            return;
        }

        var projectId = !string.IsNullOrWhiteSpace(app.Options.ProjectId)
            ? app.Options.ProjectId
            : _firebaseOptions.ProjectId;

        if (string.IsNullOrWhiteSpace(projectId))
        {
            _logger.LogWarning("Firebase ProjectId bulunamadığı için chatUsers senkronizasyonu atlandı.");
            return;
        }

        try
        {
            var env = FirebaseEnvironmentHelper.ResolveEnvironment(_hostEnvironment, _firebaseOptions.Environment);
            var firebaseUid = FirebaseEnvironmentHelper.FormatUid(user.Id, env);

            var scopedCredential = app.Options.Credential.CreateScoped(DatastoreScope);
            var accessToken = await ((ITokenAccess)scopedCredential).GetAccessTokenForRequestAsync(cancellationToken: cancellationToken);

            var url =
                $"https://firestore.googleapis.com/v1/projects/{Uri.EscapeDataString(projectId)}/databases/(default)/documents/environments/{env}/chatUsers/{Uri.EscapeDataString(firebaseUid)}" +
                "?updateMask.fieldPaths=status&updateMask.fieldPaths=displayName&updateMask.fieldPaths=updatedAt";

            var payload = new
            {
                fields = new
                {
                    status = new { stringValue = isActive ? "active" : "suspended" },
                    displayName = new { stringValue = user.FullName },
                    updatedAt = new { timestampValue = DateTime.UtcNow.ToString("O") }
                }
            };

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
                    "Firestore chatUsers senkronizasyonu başarısız oldu. Status: {Status}, Uid: {Uid}, Body: {Body}",
                    response.StatusCode,
                    firebaseUid,
                    body);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Firestore chatUsers senkronizasyonu sırasında hata oluştu. UserId: {UserId}", user.Id);
        }
    }
}
