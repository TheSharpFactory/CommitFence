using System.Collections.Generic;
using CF.App.Parts;

namespace CF.App.Rules.Page;

/// <summary>
/// What a row of the table of a file rule's page is made of: the file's words for an effect, what the product makes of them, the
/// effect's name and what a push does then.
/// </summary>
internal sealed class SettingRowRequest
{
    public IEnumerable<string> Words { get; init; }

    public EffectKind Kind { get; init; }

    public string EffectWord { get; init; }

    public string Push { get; init; }
}