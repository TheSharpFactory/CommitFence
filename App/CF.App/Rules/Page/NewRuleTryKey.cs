namespace CF.App.Rules.Page;

/// <summary>
/// Tells the plans of Try it for a rule not yet saved apart: its id and its signature. It takes the place of the tuple
/// (string Id, RuleSignature Signature): a record, so that two keys with the same values are equal, written with a normal
/// constructor.
/// </summary>
internal sealed record NewRuleTryKey
{
    public NewRuleTryKey(string id, RuleSignature signature)
    {
        Id = id;
        Signature = signature;
    }

    public string Id { get; }

    public RuleSignature Signature { get; }
}