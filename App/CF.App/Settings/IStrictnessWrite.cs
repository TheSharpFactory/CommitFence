using CF.Core.Rules;

namespace CF.App.Settings;

/// <summary>
/// One queued change of the strictness: what it makes of the strictness the file holds when its turn comes.
/// </summary>
internal interface IStrictnessWrite
{
    /// <summary>
    /// The severity word of .editorconfig the change is about, or null when it is not about one word.
    /// </summary>
    string Word { get; }

    /// <summary>
    /// The revision of the settings file the change takes back, or null when it takes nothing back.
    /// </summary>
    string UndoRevision { get; }

    Strictness Apply(Strictness current);
}