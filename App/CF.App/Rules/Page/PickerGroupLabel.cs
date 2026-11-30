namespace CF.App.Rules.Page;

/// <summary>
/// The label of a group of entries in a picker: "Read from the file".
/// </summary>
internal sealed class PickerGroupLabel : PickerItemViewModel
{
    public PickerGroupLabel(string text)
    {
        Text = text;
    }

    public string Text { get; }
}