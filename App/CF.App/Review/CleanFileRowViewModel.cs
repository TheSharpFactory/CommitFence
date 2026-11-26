namespace CF.App.Review;

internal sealed class CleanFileRowViewModel : ReviewListItemViewModel
{
    public CleanFileRowViewModel(string path, bool inPanel)
    {
        Path = path;
        InPanel = inPanel;
        var separator = path.LastIndexOf('/');
        Folder = path[..(separator + 1)];
        Name = path[(separator + 1)..];
    }

    public string Path { get; }

    public string Folder { get; }

    public string Name { get; }

    public bool InPanel { get; }
}
