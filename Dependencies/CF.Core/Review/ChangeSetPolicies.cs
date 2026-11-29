using System;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Rules.Settings;

namespace CF.Core.Review;

/// <summary>Reads exemption comments and tool rules on demand for one reviewed tree.</summary>
internal sealed class ChangeSetPolicies
{
    private readonly IGit _git;
    private readonly IReadOnlyList<ILanguage> _languages;
    private readonly ChangeSetFiles _files;
    private readonly ReviewRun _run;

    public ChangeSetPolicies(IGit git, IReadOnlyList<ILanguage> languages, ChangeSetFiles files, ReviewRun run)
    {
        _git = git;
        _languages = languages;
        _files = files;
        _run = run;
    }

    public IReadOnlyList<FileRule> ReadFileRules()
    {
        try
        {
            var settings = _files.Settings;
            var strictness = settings == null ? null : settings.Strictness;
            var listings = new FileRules(_languages).List(SettingsFileName.PathIn(_files.Tree.Folder), strictness);
            var rules = new List<FileRule>();

            foreach(var listing in listings)
            {
                rules.AddRange(listing.Rules);
            }

            return rules;
        }
        catch(RuleChangeException)
        {
            // The build diagnostic can be reported without its rule's display metadata.
            return new List<FileRule>();
        }
    }

    public IReadOnlyList<SourceExemption> ReadExemptions(Finding finding)
    {
        var tree = _files.Tree;
        var changed = ReachFilter.FindFile(finding.File, tree.ChangeSet.Files);
        var path = changed == null || changed.Path == null ? finding.File : changed.Path;
        var language = ReviewLanguages.OwnerOf(_languages, path);

        if(language == null)
            return Array.Empty<SourceExemption>();

        try
        {
            var text = _git.ReadFile(tree.Repository, tree.ChangeSet.Tree, path);

            return text == null ? Array.Empty<SourceExemption>() : ExemptionFilter.Read(language, new CodeFile(path, language.Id, text));
        }
        catch(GitException exception)
        {
            _run.AddCoverage(path, CoverageStatus.Failed, "allow comments could not be checked: " + exception.Message);

            return Array.Empty<SourceExemption>();
        }
    }
}