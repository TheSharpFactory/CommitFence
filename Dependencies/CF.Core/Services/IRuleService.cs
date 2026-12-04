using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Rules;
using CF.Core.Rules.Settings;

namespace CF.Core.Services;

/// <summary>
/// The rules of a settings file: what the command rules list and rules show do, and what the Rules screen shows.
/// </summary>
public interface IRuleService
{
    /// <summary>
    /// Every rule in effect for the settings file, in order: the rules of the shared files its <c>extends</c> names, then
    /// the file's own. A shared rule says which file it comes from in <see cref="RuleDefinition.SharedFrom" />. Throws a
    /// <see cref="SettingsException" /> when the file or a shared file is missing or wrong.
    /// </summary>
    /// <param name="settingsPath">The path of the repository settings file.</param>
    /// <returns>The effective rules in review order, including rules from shared files.</returns>
    IReadOnlyList<RuleDefinition> ListRules(string settingsPath);

    /// <summary>
    /// Everything the settings file holds: its rules, in effect and as the file itself holds them, the shared files it
    /// extends and its structure rules. Throws a <see cref="SettingsException" /> when the file or a shared file is
    /// missing or wrong.
    /// </summary>
    /// <param name="settingsPath">The path of the repository settings file.</param>
    /// <returns>The parsed settings, including the effective and local rules.</returns>
    RuleSettings ReadSettings(string settingsPath);

    /// <summary>
    /// The version the file asks for, read before the rest of the file is interpreted: the highest requires key across the
    /// file and the shared files it extends.
    /// </summary>
    /// <remarks>
    /// Nothing when the file is missing, cannot be read, is broken or has no readable value: the strict read of the
    /// file says what is wrong.
    /// </remarks>
    /// <param name="settingsPath">The path of the repository settings file.</param>
    /// <returns>The highest readable required version as text, or null when it cannot be read.</returns>
    string ReadRequires(string settingsPath);

    /// <summary>
    /// Everything the text of a settings file holds, without reading the shared files it extends: its rules in effect are
    /// then its own whole rules. Throws a <see cref="SettingsException" /> when the text is wrong.
    /// </summary>
    /// <param name="text">The settings file contents.</param>
    /// <returns>The parsed settings with the file's own whole rules in effect.</returns>
    RuleSettings ParseSettings(string text);

    /// <summary>
    /// The rule with this identifier, or nothing when the file has none. Throws a <see cref="SettingsException" /> when
    /// the file is missing or wrong.
    /// </summary>
    /// <param name="settingsPath">The path of the repository settings file.</param>
    /// <param name="ruleId">The identifier of the rule to show.</param>
    /// <returns>The effective rule with that identifier, or null when it is absent.</returns>
    RuleDefinition ShowRule(string settingsPath, string ruleId);

    /// <summary>
    /// The rules the repository's own files set for the languages' tools, one listing for each language that has
    /// such files. The repository is the folder of the settings file. Throws a <see cref="RuleChangeException" /> when
    /// such a file exists and cannot be read.
    /// </summary>
    /// <param name="settingsPath">The settings file path used to locate the repository.</param>
    /// <returns>The rule listings for languages with tool settings in the repository.</returns>
    IReadOnlyList<FileRuleListing> ListFileRules(string settingsPath);

    /// <summary>
    /// The rule of a repository file with this identifier (case does not matter), or nothing. Throws a
    /// <see cref="RuleChangeException" /> when such a file exists and cannot be read.
    /// </summary>
    /// <param name="settingsPath">The settings file path used to locate the repository.</param>
    /// <param name="ruleId">The identifier to match, ignoring case.</param>
    /// <returns>The matching rule from a repository file, or null when there is no match.</returns>
    FileRule ShowFileRule(string settingsPath, string ruleId);

    /// <summary>
    /// What the languages offer to rules: the artifact types and their properties, with value types and whether they
    /// need the build.
    /// </summary>
    /// <remarks>
    /// Given a language, only that one; given a type as well, only that type. Throws a
    /// <see cref="RuleChangeException" /> for a name the product does not have.
    /// </remarks>
    /// <param name="languageId">The language identifier, or null for all languages.</param>
    /// <param name="artifactTypeName">The artifact type name, or null for all types in each selected language.</param>
    /// <returns>The selected languages' artifact types and their properties.</returns>
    IReadOnlyList<LanguageCatalog> ListCatalogs(string languageId, string artifactTypeName);

    /// <summary>
    /// Switches a rule on or off.
    /// </summary>
    /// <remarks>
    /// A rule that is off stays in the file but is not run in a review. A shared rule is switched by an entry of the
    /// repository's own with only its id and <c>enabled</c>, which is written, or removed when the rule stands as the
    /// shared file has it. Every change below is checked as the strict reader checks a file, before anything is written; a
    /// refused change throws a <see cref="RuleChangeException" /> and leaves the file as it was. A shared rule is changed
    /// in its own file: changing its severity, its parts or removing it is refused with the file's name, and copying it to
    /// a new id makes a rule of the repository.
    /// </remarks>
    /// <param name="settingsPath">The path of the repository settings file.</param>
    /// <param name="ruleId">The identifier of the rule to switch.</param>
    /// <param name="enabled">Whether the rule runs in reviews.</param>
    void SetEnabled(string settingsPath, string ruleId, bool enabled);

    /// <summary>
    /// Makes a rule block the push or only warn.
    /// </summary>
    /// <param name="settingsPath">The path of the repository settings file.</param>
    /// <param name="ruleId">The identifier of the rule to change.</param>
    /// <param name="severity">Whether findings from the rule block the push or warn.</param>
    void SetSeverity(string settingsPath, string ruleId, Severity severity);

    /// <summary>
    /// Adds a rule at the end of the rules. It is on.
    /// </summary>
    /// <param name="settingsPath">The path of the repository settings file.</param>
    /// <param name="draft">The contents of the new rule.</param>
    void AddRule(string settingsPath, RuleDraft draft);

    /// <summary>
    /// Adds a rule just before the rule named, so that it stands at that place. It is on. The rule named must be one of the
    /// team's rules; an id that is not there is refused as every rule command refuses it.
    /// </summary>
    /// <param name="settingsPath">The path of the repository settings file.</param>
    /// <param name="draft">The contents of the new rule.</param>
    /// <param name="beforeRuleId">The identifier of the existing rule that will follow the new rule.</param>
    void AddRuleBefore(string settingsPath, RuleDraft draft, string beforeRuleId);

    /// <summary>
    /// Adds a rule just after the rule named. It is on. The rule named must be one of the team's rules.
    /// </summary>
    /// <param name="settingsPath">The path of the repository settings file.</param>
    /// <param name="draft">The contents of the new rule.</param>
    /// <param name="afterRuleId">The identifier of the existing rule that will precede the new rule.</param>
    void AddRuleAfter(string settingsPath, RuleDraft draft, string afterRuleId);

    /// <summary>
    /// Adds, right after a rule, a copy of it with a new id: the same sentence, severity, switch, paths, message and why, and
    /// the title "Copy of" and the rule's title. Refused for a new id that exists or is malformed, for a rule that is not
    /// there and for a rule of <c>.editorconfig</c>.
    /// </summary>
    /// <param name="settingsPath">The path of the repository settings file.</param>
    /// <param name="ruleId">The identifier of the rule to copy.</param>
    /// <param name="newRuleId">The identifier for the copy.</param>
    void CopyRule(string settingsPath, string ruleId, string newRuleId);

    /// <summary>
    /// Changes parts of a rule.
    /// </summary>
    /// <param name="settingsPath">The path of the repository settings file.</param>
    /// <param name="ruleId">The identifier of the rule to edit.</param>
    /// <param name="change">The parts of the rule to change and their new values.</param>
    void ChangeRule(string settingsPath, string ruleId, RuleChange change);

    /// <summary>
    /// Removes a rule.
    /// </summary>
    /// <param name="settingsPath">The path of the repository settings file.</param>
    /// <param name="ruleId">The identifier of the rule to remove.</param>
    void RemoveRule(string settingsPath, string ruleId);

    /// <summary>
    /// Runs a saved rule as it would stand after a change, on source text, saving nothing and taking no lock: what a page
    /// shows for a rule with edits that are not saved yet.
    /// </summary>
    /// <remarks>
    /// The change is built and judged exactly as <see cref="ChangeRule" /> would build and judge it, so an edit that a save
    /// would refuse is refused here with the same <see cref="RuleChangeException" />.
    /// </remarks>
    /// <param name="request">The settings file, the rule, the change, and the source text with the name it is reported under.</param>
    /// <returns>What the changed rule says of each artifact of the source, or why it could not be tried.</returns>
    RuleTryResult TryChangedRule(RuleTrialRequest request);

    /// <summary>
    /// Runs a rule that is not saved yet, as <see cref="AddRule" /> would add it, on pasted code, saving nothing and taking
    /// no lock. A draft that adding would refuse is refused here with the same <see cref="RuleChangeException" />.
    /// </summary>
    /// <param name="settingsPath">The path of the repository settings file.</param>
    /// <param name="draft">The contents of the proposed rule.</param>
    /// <param name="code">The pasted code to check.</param>
    /// <returns>The verdict for each artifact, or the reason the rule could not be tried.</returns>
    RuleTryResult TryNewRule(string settingsPath, RuleDraft draft, string code);

    /// <summary>
    /// Runs a rule on pasted code and says, for each artifact of the rule's type, whether the code breaks the rule, follows
    /// it, or is not covered by it.
    /// </summary>
    /// <remarks>
    /// The code is judged by the analysis a review uses, with no build. A rule that reads the file's name, or that is for a
    /// project or a solution file, a const field needed as a constant or the compiler's warnings, is not tried, and the
    /// result says why. The paths of the rule are not applied: pasted code has no file.
    /// </remarks>
    /// <param name="settingsPath">The path of the repository settings file.</param>
    /// <param name="ruleId">The identifier of the rule to try.</param>
    /// <param name="code">The pasted code to check.</param>
    /// <returns>The verdict for each artifact, or the reason the rule could not be tried.</returns>
    RuleTryResult TryRuleOnCode(string settingsPath, string ruleId, string code);

    /// <summary>
    /// Runs a rule on the code of a file and says, for each artifact of the rule's type, whether the code breaks the rule,
    /// follows it, or is not covered by it.
    /// </summary>
    /// <remarks>
    /// A file of code is judged by the analysis a review uses, with no build, whatever its ending. A project or a solution file
    /// is read as it is written. The paths of the rule are matched against the path of the file from the folder of the
    /// settings file; a file outside them is not covered.
    /// </remarks>
    /// <param name="settingsPath">The path of the repository settings file.</param>
    /// <param name="ruleId">The identifier of the rule to try.</param>
    /// <param name="filePath">The path of the file; it must exist.</param>
    /// <param name="repositoryFolder">The work folder of the repository the file is in: the build files of the file's project are read no higher than it. Null when the file is in no repository: the project is then looked for no higher than the folder of the settings file, and nothing above the project's folder is read.</param>
    /// <returns>The verdict for each artifact, or the reason the rule could not be tried, with what the reading of the file's project could not tell.</returns>
    RuleTryResult TryRuleOnFile(string settingsPath, string ruleId, string filePath, string repositoryFolder);
}