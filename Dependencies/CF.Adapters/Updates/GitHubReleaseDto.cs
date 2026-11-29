using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CF.Adapters.Updates;

/// <summary>The fields CommitFence uses from a GitHub release.</summary>
internal sealed record GitHubReleaseDto
{
    public GitHubReleaseDto(string tagName, string htmlUrl, string body, List<GitHubReleaseAssetDto> assets)
    {
        TagName = tagName;
        HtmlUrl = htmlUrl;
        Body = body;
        Assets = assets;
    }

    [JsonPropertyName("tag_name")]
    public string TagName { get; }

    [JsonPropertyName("html_url")]
    public string HtmlUrl { get; }

    [JsonPropertyName("body")]
    public string Body { get; }

    [JsonPropertyName("assets")]
    public List<GitHubReleaseAssetDto> Assets { get; }
}