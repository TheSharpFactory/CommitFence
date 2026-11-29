using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CF.Tests.Wire;

/// <summary>
/// GitHub's answer for a release as the tests write it, with GitHub's own key names, kept apart from the product's
/// reader so that a wrong key on either side shows.
/// </summary>
internal sealed record ReleaseWire
{
    public ReleaseWire(string tagName, string htmlUrl, string body, List<ReleaseAssetWire> assets)
    {
        TagName = tagName;
        HtmlUrl = htmlUrl;
        Body = body;
        Assets = assets;
    }

    [JsonPropertyName("tag_name")]
    public string TagName { get; init; }

    [JsonPropertyName("html_url")]
    public string HtmlUrl { get; init; }

    [JsonPropertyName("body")]
    public string Body { get; init; }

    [JsonPropertyName("assets")]
    public List<ReleaseAssetWire> Assets { get; init; }
}