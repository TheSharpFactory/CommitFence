using System.Collections.Generic;
using CF.Core.Ports;

namespace CF.Core.Changes;

/// <summary>
/// What one ref, one staged state or one range changed: the tree under review and the files that differ from the tree
/// before it.
/// </summary>
public sealed class ChangeSet
{
    private ChangeSet(ChangeSetRequest request, IReadOnlyList<string> ruleFilesChanged, string wholeFolder)
    {
        Label = request.Label;
        BeforeTree = request.BeforeTree;
        Tree = request.Tree;
        Files = request.Files;
        RuleFilesChanged = ruleFilesChanged;
        Note = request.Note;
        WholeFolder = wholeFolder;
        HasUncommittedWork = false;
        Commit = string.Empty;
    }

    private ChangeSet(ChangeSet source)
    {
        Label = source.Label;
        BeforeTree = source.BeforeTree;
        Tree = source.Tree;
        Files = source.Files;
        RuleFilesChanged = source.RuleFilesChanged;
        Note = source.Note;
        WholeFolder = source.WholeFolder;
        HasUncommittedWork = source.HasUncommittedWork;
        Commit = source.Commit;
        Origin = source.Origin;
    }

    /// <summary>
    /// What this is, such as the ref: used when the result says what was looked at.
    /// </summary>
    public string Label { get; private init; }

    /// <summary>
    /// The tree under review, as git names it; empty when there is nothing to review.
    /// </summary>
    public string Tree { get; private init; }

    /// <summary>
    /// The files that changed.
    /// </summary>
    public IReadOnlyList<ChangedFile> Files { get; private init; }

    /// <summary>
    /// The paths of rule files (.editorconfig, commitfence.json) the change touched.
    /// </summary>
    public IReadOnlyList<string> RuleFilesChanged { get; private init; }

    /// <summary>
    /// The tree before the change, as git names it; the empty tree when the change starts from nothing, and empty when
    /// there is nothing to review.
    /// </summary>
    public string BeforeTree { get; private init; }

    /// <summary>
    /// A plain sentence on what was looked at, shown in the summary.
    /// </summary>
    public string Note { get; private init; }

    /// <summary>
    /// Whether this is the whole of a folder read against nothing: every file under it is an added file and every line
    /// is touched, so nothing is "already known" and nothing is changed.
    /// </summary>
    /// <remarks>
    /// The filters of what a change touched need no branch for it, because every line is touched. What does read it is
    /// what must say something else or look elsewhere: the words, which violations are in scope, the projects that
    /// depend on the files.
    /// </remarks>
    public bool IsWholeReview
    {
        get { return WholeFolder != null; }
    }

    /// <summary>The reviewed folder relative to the repository, empty for the root and null for a change.</summary>
    public string WholeFolder { get; private init; }

    /// <summary>
    /// The full id of the commit this change set is about, resolved once when it was taken: the commit the index is compared
    /// with for a staged review, the commit read for a whole review, the head of a range and the tip of a pushed ref; empty
    /// when there is none.
    /// </summary>
    public string Commit { get; private init; }

    /// <summary>
    /// Where <see cref="Tree" /> comes from: the tree of a commit (a range, a pushed ref, a whole review) unless the change
    /// set was taken from what is staged.
    /// </summary>
    public TreeOrigin Origin { get; private init; } = TreeOrigin.Commit;

    /// <summary>
    /// Whether the working folder holds changes that are not committed and so are not part of this review.
    /// </summary>
    public bool HasUncommittedWork { get; private init; }

    /// <summary>
    /// What this change set calls its files in a sentence: the files of a change are "changed files", the files of a
    /// whole review are just "files".
    /// </summary>
    /// <param name="count">How many files the sentence is about.</param>
    /// <returns>The noun for that many files, with "changed" before it for a change.</returns>
    public string NameOfFiles(int count)
    {
        var noun = count == 1 ? "file" : "files";

        return IsWholeReview ? noun : "changed " + noun;
    }

    /// <summary>
    /// What this change set calls the tree under review, as opposed to the tree before it.
    /// </summary>
    /// <returns>The phrase that names the tree after the change.</returns>
    public string NameOfTreeAfter()
    {
        return IsWholeReview ? "the tree under review" : "the tree after the push";
    }

    /// <summary>
    /// The same change set with one more sentence on what was looked at.
    /// </summary>
    /// <param name="sentence">The sentence to add after the note.</param>
    /// <returns>A copy of this change set whose note ends with the sentence.</returns>
    public ChangeSet WithNote(string sentence)
    {
        return new ChangeSet(this) { Note = Note + " " + sentence };
    }

    /// <summary>
    /// The same change set, marked as left alone by the working folder's changes that are not committed.
    /// </summary>
    /// <param name="sentence">The sentence to add after the note.</param>
    /// <returns>A copy of this change set that has uncommitted work, whose note ends with the sentence.</returns>
    public ChangeSet WithUncommittedWork(string sentence)
    {
        return new ChangeSet(this) { Note = Note + " " + sentence, HasUncommittedWork = true };
    }

    /// <summary>
    /// The same change set, naming the commit it was taken against.
    /// </summary>
    /// <param name="commit">The full id of the commit.</param>
    /// <returns>A copy of this change set that names the commit.</returns>
    public ChangeSet WithCommit(string commit)
    {
        return new ChangeSet(this) { Commit = commit };
    }

    /// <summary>
    /// The same change set, whose tree was written from what is staged.
    /// </summary>
    /// <returns>A copy of this change set that says its tree comes from the staged index.</returns>
    public ChangeSet WithStagedTree()
    {
        return new ChangeSet(this) { Origin = TreeOrigin.StagedIndex };
    }

    /// <summary>
    /// What a push, the staged content or a range changed: the files that differ between the tree before and the tree.
    /// </summary>
    /// <param name="request">What was compared: the label, the two trees, the files that differ and the note.</param>
    /// <param name="ruleFilesChanged">The paths of the rule files (.editorconfig, commitfence.json) the change touched.</param>
    /// <returns>The change set of the request.</returns>
    public static ChangeSet ForChanges(ChangeSetRequest request, IReadOnlyList<string> ruleFilesChanged)
    {
        return new ChangeSet(request, ruleFilesChanged, null);
    }

    /// <summary>
    /// The whole of a folder of the tree, read against nothing: each file is an added file with every line touched.
    /// Nothing changed, so no rule file changed.
    /// </summary>
    /// <param name="request">What is reviewed: the label, the two trees, the files and the note.</param>
    /// <param name="folder">The folder of the tree that is reviewed, from the top of the repository; empty for all of it.</param>
    /// <returns>The change set of the whole folder.</returns>
    public static ChangeSet ForWholeReview(ChangeSetRequest request, string folder = "")
    {
        return new ChangeSet(request, new List<string>(), folder);
    }

    /// <summary>
    /// A change set that has nothing to review, with the reason.
    /// </summary>
    /// <param name="label">What was looked at, such as the ref.</param>
    /// <param name="reason">Why there is nothing to review.</param>
    /// <returns>A change set with no tree and no files.</returns>
    public static ChangeSet Nothing(string label, string reason)
    {
        var request = new ChangeSetRequest
        {
            Label = label,
            BeforeTree = string.Empty,
            Tree = string.Empty,
            Files = new List<ChangedFile>(),
            Note = $"{label}: {reason}."
        };

        return ForChanges(request, new List<string>());
    }
}