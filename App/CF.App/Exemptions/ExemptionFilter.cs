namespace CF.App.Exemptions;

/// <summary>
/// The view of the exemptions that is chosen, which narrows the list.
/// </summary>
internal enum ExemptionFilter
{
    None,

    WithoutReason,

    Rule
}