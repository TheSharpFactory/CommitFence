using System.Collections.Generic;

namespace CF.App.Rules.Page;

/// <summary>
/// Tells the "Try it" panel what the page holds now: the artifact it is about, the properties its conditions can read, and, when
/// the sentence is complete, the rule to try on code.
/// </summary>
internal sealed class RuleTryFeed
{
    private readonly RulePageViewModel _page;
    private readonly IRuleChanges _changes;

    public RuleTryFeed(RulePageViewModel page, IRuleChanges changes)
    {
        _page = page;
        _changes = changes;
    }

    /// <summary>
    /// Gives the panel the page's sentence. A page that holds a rule not in the settings file yet is tried as a new rule.
    /// </summary>
    public void Send(bool isNewRule)
    {
        _page.TryIt.ReadsFileName = ReadsFileName();
        _page.TryIt.SentenceChanged(ArtifactSentenceWord(), PropertyNamesOffered(), PlanToTry(isNewRule));
    }

    private bool ReadsFileName()
    {
        foreach(var condition in _page.AllConditions())
        {
            if(condition.Descriptor != null && condition.Descriptor.ReadsFileName)
                return true;
        }

        return false;
    }

    private string ArtifactSentenceWord()
    {
        if(_page.ArtifactName == null)
            return "the artifact";

        return _page.ArtifactWords;
    }

    private List<string> PropertyNamesOffered()
    {
        var names = new List<string>();

        foreach(var property in _page.PropertiesOffered())
        {
            names.Add(property.Name);
        }

        return names;
    }

    private TryPlan PlanToTry(bool isNewRule)
    {
        if(!_page.IsComplete)
            return null;

        return ToPlan(isNewRule);
    }

    /// <summary>
    /// The rule as the page holds it, with its edits and its switch and effect as saved, ready to be tried on code.
    /// </summary>
    private TryPlan ToPlan(bool isNewRule)
    {
        var key = RuleOfPage.Signature(_page);

        if(isNewRule)
        {
            var trial = new NewRuleTrial(_changes, RuleOfPage.Draft(_page));

            return new TryPlan(new NewRuleTryKey(_page.Id, key), trial.Run);
        }

        var changedTrial = new ChangedRuleTrial(_changes, _page.Id, RuleOfPage.Change(_page));

        return new TryPlan(key, changedTrial.Run);
    }
}