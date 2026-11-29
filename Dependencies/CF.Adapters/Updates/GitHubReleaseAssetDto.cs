using System.Text.Json.Serialization;

namespace CF.Adapters.Updates;

/// <summary>A file attached to a GitHub release.</summary>
internal sealed record GitHubReleaseAssetDto
{
    public GitHubReleaseAssetDto(string name, string browserDownloadUrl)
    {
        Name = name;
        BrowserDownloadUrl = browserDownloadUrl;
    }

    [JsonPropertyName("name")]
    public string Name { get; }

    [JsonPropertyName("browser_download_url")]
    public string BrowserDownloadUrl { get; }
}