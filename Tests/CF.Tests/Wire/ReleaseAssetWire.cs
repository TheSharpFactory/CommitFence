using System.Text.Json.Serialization;

namespace CF.Tests.Wire;

/// <summary>A download of a release in GitHub's answer, with GitHub's own key names.</summary>
internal sealed record ReleaseAssetWire
{
    public ReleaseAssetWire(string name, string browserDownloadUrl)
    {
        Name = name;
        BrowserDownloadUrl = browserDownloadUrl;
    }

    [JsonPropertyName("name")]
    public string Name { get; init; }

    [JsonPropertyName("browser_download_url")]
    public string BrowserDownloadUrl { get; init; }
}