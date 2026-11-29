using System;
using System.Collections.Generic;
using System.Globalization;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;

namespace CF.App.Rules;

/// <summary>
/// The writes of the Rules screen to the settings file: each change made and the list read again after it, the message of a
/// refusal given back (nothing when the write worked), and when each rule was last written.
/// </summary>
internal sealed class RuleWrites
{
    private readonly IRuleService _rules;
    private readonly OpenedFolder _folder;
    private readonly IClock _clock;
    private readonly Action _reload;
    private readonly Dictionary<string, DateTimeOffset> _savedAt = new Dictionary<string, DateTimeOffset>(StringComparer.Ordinal);

    public RuleWrites(IRuleService rules, OpenedFolder folder, IClock clock, Action reload)
    {
        _rules = rules;
        _folder = folder;
        _clock = clock;
        _reload = reload;
    }

    /// <summary>When a rule was last written from this screen, in words; null when it was not, or when there is no clock.</summary>
    public string SavedWhen(string ruleId)
    {
        if(_clock == null || !_savedAt.TryGetValue(ruleId, out var at))
            return null;

        var then = _clock.ToLocalTime(at);
        var now = _clock.ToLocalTime(_clock.Now);
        var time = then.ToString("HH:mm", CultureInfo.InvariantCulture);

        if(then.Date == now.Date)
            return $"today at {time}";

        return $"on {then.ToString("d MMMM", CultureInfo.InvariantCulture)} at {time}";
    }

    /// <summary>Switches a rule on or off and shows what the file says after it; the message of a refusal, or nothing.</summary>
    public string SetEnabled(string ruleId, bool enabled)
    {
        try
        {
            _rules.SetEnabled(_folder.SettingsPath, ruleId, enabled);
            _reload();

            return null;
        }
        catch(Exception exception) when(IsRefusal(exception))
        {
            return RefusalOf(exception);
        }
    }

    /// <summary>Makes a rule block or warn and shows what the file says after it; the message of a refusal, or nothing.</summary>
    public string SetSeverity(string ruleId, Severity severity)
    {
        try
        {
            _rules.SetSeverity(_folder.SettingsPath, ruleId, severity);
            _reload();

            return null;
        }
        catch(Exception exception) when(IsRefusal(exception))
        {
            return RefusalOf(exception);
        }
    }

    /// <summary>Removes a rule and shows what the file says after it; the message of a refusal, or nothing.</summary>
    public string RemoveRule(string ruleId)
    {
        try
        {
            _rules.RemoveRule(_folder.SettingsPath, ruleId);
            _reload();

            return null;
        }
        catch(Exception exception) when(IsRefusal(exception))
        {
            return RefusalOf(exception);
        }
    }

    /// <summary>
    /// Writes the title and the sentence of a rule. The moment is kept before the write, because the page reads it while the write
    /// is still reloading it; a refused write forgets it again. The message of a refusal, or nothing.
    /// </summary>
    public string ChangeRule(string ruleId, RuleChange change)
    {
        var before = Stamp(ruleId);
        var message = (string)null;

        try
        {
            _rules.ChangeRule(_folder.SettingsPath, ruleId, change);
            _reload();
        }
        catch(Exception exception) when(IsRefusal(exception))
        {
            message = RefusalOf(exception);
        }

        return Settle(ruleId, before, message);
    }

    /// <summary>
    /// Adds a rule after another, or at the end when no rule is named, and keeps the moment as ChangeRule does. The message of a
    /// refusal, or nothing.
    /// </summary>
    public string AddRule(RuleDraft draft, string afterRuleId)
    {
        var before = Stamp(draft.Id);
        var message = (string)null;

        try
        {
            AddAt(draft, afterRuleId);
            _reload();
        }
        catch(Exception exception) when(IsRefusal(exception))
        {
            message = RefusalOf(exception);
        }

        return Settle(draft.Id, before, message);
    }

    /// <summary>
    /// Puts a removed rule back before the rule that followed it, or at the end, switched off when it was off. The message of a
    /// refusal, or nothing.
    /// </summary>
    public string BringBack(RemovedRule removed)
    {
        try
        {
            PutBack(removed);
            _reload();

            return null;
        }
        catch(Exception exception) when(IsRefusal(exception))
        {
            return RefusalOf(exception);
        }
    }

    /// <summary>Tries a saved rule as a page holds it, on code; a settings file that cannot be read or a change that is refused is the answer's refusal.</summary>
    public TryAnswer TryChangedRule(string ruleId, RuleChange change, string code)
    {
        var request = new RuleTrialRequest
        {
            SettingsPath = _folder.SettingsPath,
            RuleId = ruleId,
            Change = change,
            SourceText = code
        };

        try
        {
            return TryAnswer.Of(_rules.TryChangedRule(request));
        }
        catch(Exception exception) when(IsRefusal(exception))
        {
            return TryAnswer.Refused(RefusalOf(exception));
        }
    }

    /// <summary>Tries a rule that is not saved yet on code; a settings file that cannot be read or a change that is refused is the answer's refusal.</summary>
    public TryAnswer TryNewRule(RuleDraft draft, string code)
    {
        try
        {
            return TryAnswer.Of(_rules.TryNewRule(_folder.SettingsPath, draft, code, null));
        }
        catch(Exception exception) when(IsRefusal(exception))
        {
            return TryAnswer.Refused(RefusalOf(exception));
        }
    }

    private static bool IsRefusal(Exception exception)
    {
        return exception is SettingsException || exception is RuleChangeException;
    }

    private string RefusalOf(Exception exception)
    {
        if(exception is SettingsException settingsFailure)
            return SettingsFileName.FormatError(_folder.SettingsPath, settingsFailure);

        return exception.Message;
    }

    /// <summary>
    /// Keeps the moment of a write before it is made and gives back the one that stood before, if any.
    /// </summary>
    private DateTimeOffset? Stamp(string ruleId)
    {
        var before = (DateTimeOffset?)null;

        if(_savedAt.TryGetValue(ruleId, out var earlier))
            before = earlier;

        if(_clock != null)
            _savedAt[ruleId] = _clock.Now;

        return before;
    }

    /// <summary>
    /// A refused write puts the earlier moment back, or none when there was none.
    /// </summary>
    private string Settle(string ruleId, DateTimeOffset? before, string message)
    {
        if(message == null)
            return null;

        if(before.HasValue)
        {
            _savedAt[ruleId] = before.Value;
        }
        else
        {
            _savedAt.Remove(ruleId);
        }

        return message;
    }

    private void AddAt(RuleDraft draft, string afterRuleId)
    {
        if(afterRuleId == null)
        {
            _rules.AddRule(_folder.SettingsPath, draft);
        }
        else
        {
            _rules.AddRuleAfter(_folder.SettingsPath, draft, afterRuleId);
        }
    }

    private void PutBack(RemovedRule removed)
    {
        var draft = removed.Draft();

        if(removed.Before == null)
        {
            _rules.AddRule(_folder.SettingsPath, draft);
        }
        else
        {
            _rules.AddRuleBefore(_folder.SettingsPath, draft, removed.Before);
        }

        if(!removed.Rule.Enabled)
            _rules.SetEnabled(_folder.SettingsPath, draft.Id, false);
    }
}