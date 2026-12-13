namespace BuildingBlocks.Infrastructure.Firebase;

public class FirebaseOptions
{
    public const string SectionName = "Firebase";

    public string ProjectId { get; set; } = string.Empty;
    public string? CredentialsPath { get; set; }
    public string? CredentialsJson { get; set; }

    /// <summary>
    /// Opsiyonel ortam adı override ("development" veya "production"). Boşsa IHostEnvironment'tan türetilir.
    /// </summary>
    public string? Environment { get; set; }
}
