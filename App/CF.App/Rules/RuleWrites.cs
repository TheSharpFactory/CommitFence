using System;
using System.Collections.Generic;
using System.Globalization;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;

namespace CF.App.Rules;

/// <summary>
/// The writes of the Rules screen to the settings file: each change made and the list read again after it, the message of a
/// refusal given back, and when each rule was last written.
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

        return then.Date == now.Date ? $"today at {time}" : $"on {then.ToString("d MMMM", CultureInfo.InvariantCulture)} at {time}";
    }

    /// <summary>
    /// Runs a write of a rule and remembers when it was made. The moment is kept before the write, because the page reads it while
    /// the write is still reloading it; a refused write forgets it again.
    /// </summary>
    public string Written(string ruleId, Func<string> write)
    {
        var before = _savedAt.TryGetValue(ruleId, out var earlier) ? earlier : (DateTimeOffset?)null;

        if(_clock != null)
            _savedAt[ruleId] = _clock.Now;

        var message = write();

        if(message != null)
        {
            if(!before.HasValue)
            {
                _savedAt.Remove(ruleId);
            }
            else
            {
                _savedAt[ruleId] = before.Value;
            }
        }

        return message;
    }

    /// <summary>
    /// Makes a change and shows what the file says after it. The message of a refusal is given back, to stand where the
    /// person made the change; nothing is given back when it worked.
    /// </summary>
    public string Attempt(Action change)
    {
        try
        {
            change();
            _reload();
        }
        catch(SettingsException exception)
        {
            return SettingsFileName.FormatError(_folder.SettingsPath, exception);
        }
        catch(RuleChangeException exception)
        {
            return exception.Message;
        }

        return null;
    }

    /// <summary>Runs a trial of a rule; a settings file that cannot be read or a change that is refused is the answer's refusal.</summary>
    public TryAnswer Answer(Func<RuleTryResult> attempt)
    {
        try
        {
            return TryAnswer.Of(attempt());
        }
        catch(SettingsException exception)
        {
            return TryAnswer.Refused(SettingsFileName.FormatError(_folder.SettingsPath, exception));
        }
        catch(RuleChangeException exception)
        {
            return TryAnswer.Refused(exception.Message);
        }
    }

    /// <summary>Adds a rule after another, or at the end when no rule is named.</summary>
    public void AddAt(RuleDraft draft, string afterRuleId)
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

    /// <summary>Puts a removed rule back before the rule that followed it, or at the end, switched off when it was off.</summary>
    public void BringBack(RemovedRule removed)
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