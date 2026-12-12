namespace CF.App.Review;

/// <summary>
/// One segment of the choice of what to review: the push, the staged changes (what the next commit would record), a folder, or
/// the unstaged changes (what was changed on disk since the last git add).
/// </summary>
internal sealed class ReviewChoiceViewModel
{
    public ReviewChoiceViewModel(string label, string iconKey, bool isAvailable)
    {
        Label = label;
        IconKey = iconKey;
        IsAvailable = isAvailable;
    }

    public string Label { get; }

    public string IconKey { get; }

    public bool IsChanges
    {
        get
        {
            return IconKey == "branch";
        }
    }

    public bool IsStaged
    {
        get
        {
            return IconKey == "staged";
        }
    }

    public bool IsFolder
    {
        get
        {
            return IconKey == "folder";
        }
    }

    public bool IsUnstaged
    {
        get
        {
            return IconKey == "unstaged";
        }
    }

    public bool IsAvailable { get; }

    public string SpokenName
    {
        get
        {
            if(!IsAvailable)
                return Label + ", not available yet";

            if(IsStaged)
                return "Staged changes, what the next commit would record";

            return IsUnstaged ? "Unstaged changes, what you changed on disk since the last git add" : Label;
        }
    }
}