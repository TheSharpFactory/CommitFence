namespace CF.App.Rules.Page;

/// <summary>
/// What the head of the page says about saving the rule.
/// </summary>
internal enum SaveStateKind
{
    Saved,
    Unsaved,
    CannotSave
}