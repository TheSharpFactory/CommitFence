using System.Text.Json.Serialization;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// One kept compiler warning for a project and framework.
/// </summary>
internal sealed class KeptWarningDto
{
    [JsonPropertyName("file")]
    public string? File { get; set; }

    [JsonPropertyName("startLine")]
    public int StartLine { get; set; }

    [JsonPropertyName("startColumn")]
    public int StartColumn { get; set; }

    [JsonPropertyName("endLine")]
    public int EndLine { get; set; }

    [JsonPropertyName("endColumn")]
    public int EndColumn { get; set; }

    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }
}
