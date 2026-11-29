namespace CF.App.Shell;

/// <summary>
/// One notice to show on the interface's thread, for an error found on another thread. What a lambda would have captured are its
/// fields (rule 15).
/// </summary>
internal sealed class NoticeWork
{
    private readonly ErrorNoticeViewModel _notice;
    private readonly string _text;

    public NoticeWork(ErrorNoticeViewModel notice, string text)
    {
        _notice = notice;
        _text = text;
    }

    public void Run()
    {
        _notice.Show(_text);
    }
}