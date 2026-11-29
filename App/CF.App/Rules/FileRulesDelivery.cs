using System.Threading.Tasks;
using Avalonia.Threading;

namespace CF.App.Rules;

/// <summary>
/// Brings one reading of the rules of .editorconfig from the thread that made it to the interface's thread: the group shows
/// it there, unless a newer reading was asked for meanwhile.
/// </summary>
internal sealed class FileRulesDelivery
{
    private readonly FileRulesGroup _group;
    private readonly int _generation;
    private Task<FileRulesAnswer> _finished;

    public FileRulesDelivery(FileRulesGroup group, int generation)
    {
        _group = group;
        _generation = generation;
    }

    /// <summary>
    /// Runs when the reading is finished, on the thread that read: posts the showing to the interface's thread.
    /// </summary>
    public void Deliver(Task<FileRulesAnswer> finished)
    {
        _finished = finished;
        Dispatcher.UIThread.Post(Show);
    }

    private void Show()
    {
        _group.Show(_generation, _finished.Result);
    }
}