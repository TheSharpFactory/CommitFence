namespace CF.Tests.Review.Support;

/// <summary>
/// One write to the user's git settings: a record, so that a test compares writes by their values.
/// </summary>
internal sealed record GitSettingWrite
{
    public GitSettingWrite(string key, string value)
    {
        Key = key;
        Value = value;
    }

    public string Key { get; }

    public string Value { get; }
}