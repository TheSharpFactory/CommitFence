using System;
using System.Collections.Generic;
using System.Xml.Linq;
using CF.Core.Rules;

namespace CF.Analysis.Build;

/// <summary>
/// One evaluation of the usings of one project, as MSBuild evaluates it, with no build: first the properties of every file in
/// import order (Directory.Build.props, the project, Directory.Build.targets), then the Using items in import order, with the
/// SDK's own group after Directory.Build.props. The branch of a Choose is picked once, in the pass of the properties, and the
/// items are those of that branch. Directory.Build.targets is read only when ImportDirectoryBuildTargets, as the props and the
/// project leave it, is empty or true. Whatever cannot be told without building goes the way of fewer usings: an item to add
/// is not taken, an item to remove is applied, a project that imports a file the evaluation does not follow gets no using at
/// all, and a note says so.
/// </summary>
internal sealed class ProjectEvaluation
{
    private static string SdkUsings { get; } = "the usings the .NET SDK adds with ImplicitUsings";

    private static string NotAdded { get; } = "is not added";

    private static string Applied { get; } = "is applied";

    private static string RemovesAll { get; } = "removes every using before it";

    private static string RemovesChanged { get; } = "removes the using it changes";

    private static string EnableWord { get; } = "enable";

    // the condition under which MSBuild imports Directory.Build.targets, once it has set an empty switch to true
    private static string TargetsCondition { get; } = "'$(ImportDirectoryBuildTargets)' == '' Or '$(ImportDirectoryBuildTargets)' == 'true'";

    private static string WhetherTargets { get; } = "whether Directory.Build.targets is imported";

    private readonly IReadOnlyList<BuildFile> _files;
    private readonly Func<SdkUsingList> _sdk;
    private readonly List<UsingItem> _items = new List<UsingItem>();
    private readonly List<BuildOrigin> _imports = new List<BuildOrigin>();
    private readonly BuildNotes _notes = new BuildNotes();
    private readonly Dictionary<XElement, BranchCondition> _whens = new Dictionary<XElement, BranchCondition>(ReferenceEqualityComparer.Instance);
    private ConditionAnswer _readsTargets = ConditionAnswer.True;
    private string _cause;

    /// <summary>
    /// Starts an evaluation.
    /// </summary>
    /// <param name="files">The files of the project's build, in import order.</param>
    /// <param name="sdk">Gives the SDK's own list, asked only when a file sets ImplicitUsings.</param>
    /// <param name="targetFramework">The one framework of this evaluation, which no file can change; null to take it from the files.</param>
    public ProjectEvaluation(IReadOnlyList<BuildFile> files, Func<SdkUsingList> sdk, string targetFramework)
    {
        _files = files;
        _sdk = sdk;

        if(targetFramework != null)
            Properties.SetGlobal(BuildProperties.TargetFramework, targetFramework);
    }

    /// <summary>The properties once the evaluation has run.</summary>
    public BuildProperties Properties { get; } = new BuildProperties();

    /// <summary>What could not be told, once the evaluation has run.</summary>
    public IReadOnlyList<ProjectNote> Notes
    {
        get { return _notes.All; }
    }

    /// <summary>
    /// Whether the evaluation, once it has run, followed every file of the build: no import is made, or may be, that it does
    /// not follow, neither by an Import nor by a property that names a file to import around Directory.Build.targets or in its
    /// place, and it is known whether Directory.Build.targets is read.
    /// </summary>
    public bool FollowsEveryFile { get; private set; }

    /// <summary>
    /// Runs the evaluation.
    /// </summary>
    /// <returns>The lines of the global usings, each once, in the order of their items.</returns>
    public List<string> Run()
    {
        var importsCustom = false;

        foreach(var file in _files)
        {
            if(file.Role == BuildFileRole.Targets)
                DecideTargets(file);

            if(Reads(file))
                PropertiesIn(file, file.Root.Elements(), ConditionAnswer.True);

            // read as the project leaves it, whether or not Directory.Build.targets is imported
            if(file.Role == BuildFileRole.Project)
                importsCustom = MayBeSet(BuildProperties.CustomBeforeDirectoryBuildTargets) || MayImportCustomTargets();
        }

        // read last, as Directory.Build.targets leaves it
        if(MayBeSet(BuildProperties.CustomAfterDirectoryBuildTargets))
            importsCustom = true;

        FollowsEveryFile = _imports.Count == 0 && !importsCustom && _readsTargets != ConditionAnswer.Undecided;
        InferFramework();
        ItemsOf(BuildFileRole.Props);
        SdkItems();
        ItemsOf(BuildFileRole.Project);
        ItemsOf(BuildFileRole.Targets);

        // a file the analysis does not follow may add or remove any using, so the project is read with none
        if(_imports.Count > 0)
        {
            NoteImports();
            return new List<string>();
        }

        if(_readsTargets == ConditionAnswer.Undecided)
            return new List<string>();

        return Lines();
    }

    // MSBuild imports Directory.Build.targets after the project, under the switch as the props and the project leave it; a
    // switch that cannot be told may leave out any using of that file, so the project is then read with none
    private void DecideTargets(BuildFile targets)
    {
        var reader = new BuildCondition(TargetsCondition, Properties);

        _readsTargets = reader.Answer();

        if(_readsTargets == ConditionAnswer.Undecided)
            _notes.AddUndecided(Properties, reader.UnknownProperty, new BuildOrigin(targets.Path, WhetherTargets), "is not known and the usings of the project are not read");
    }

    // MSBuild imports the file DirectoryBuildTargetsPath names in place of the nearest Directory.Build.targets, under the same
    // switch; both are read as the props and the project leave them, whether or not there is a Directory.Build.targets
    private bool MayImportCustomTargets()
    {
        return MayBeSet(BuildProperties.DirectoryBuildTargetsPath) && new BuildCondition(TargetsCondition, Properties).Answer() != ConditionAnswer.False;
    }

    // whether the files read so far set the property to a text, or to something that cannot be told
    private bool MayBeSet(string name)
    {
        var value = Properties.Get(name);

        return value.Known ? value.Text.Length > 0 : Properties.OriginOf(name) != null;
    }

    private bool Reads(BuildFile file)
    {
        return file.Role != BuildFileRole.Targets || _readsTargets == ConditionAnswer.True;
    }

    private void PropertiesIn(BuildFile file, IEnumerable<XElement> elements, ConditionAnswer outer)
    {
        foreach(var element in elements)
        {
            var name = element.Name.LocalName;

            if(Is(name, BuildNames.PropertyGroup))
            {
                var answer = ConditionAnswers.Both(outer, Decide(element));

                if(answer == ConditionAnswer.False)
                    continue;

                foreach(var property in element.Elements())
                {
                    Assign(file, property, ConditionAnswers.Both(answer, Decide(property)));
                }
            }
            else if(Is(name, BuildNames.Choose))
            {
                Choose(file, element, outer, false);
            }
            else if(Is(name, BuildNames.Import))
            {
                RememberImport(file, element, outer);
            }
            else if(Is(name, BuildNames.ImportGroup))
            {
                ImportsIn(file, element, outer);
            }
        }
    }

    private void Assign(BuildFile file, XElement property, ConditionAnswer answer)
    {
        if(answer == ConditionAnswer.False)
            return;

        var name = property.Name.LocalName;
        var value = Properties.Expand(property.Value.AsSpan().Trim());
        var tag = "<" + name + ">";

        if(answer == ConditionAnswer.True && value.Known)
        {
            Properties.Set(name, value.Text);
            return;
        }

        if(answer == ConditionAnswer.True)
        {
            Properties.MakeUnknown(name, new BuildOrigin(file.Path, "the value of " + tag));
            return;
        }

        var current = Properties.Get(name);

        // an assignment that may or may not happen leaves a known value as it is only when it writes that same value
        if(value.Known && current.Known && string.Equals(value.Text, current.Text, StringComparison.Ordinal))
            return;

        Properties.MakeUnknown(name, new BuildOrigin(file.Path, "the condition of " + tag));
    }

    // a When applies when no earlier When applied and its own condition holds; Otherwise when none applied. The condition of a
    // When is read in the pass of the properties, and the pass of the items takes what it said then, as MSBuild does
    private void Choose(BuildFile file, XElement choose, ConditionAnswer outer, bool items)
    {
        var enclosing = _cause;
        var taken = ConditionAnswer.False;
        var takenCause = enclosing;

        foreach(var branch in choose.Elements())
        {
            var name = branch.Name.LocalName;
            var applies = ConditionAnswer.False;

            // a branch undecided only because an earlier one is names the cause of that earlier one
            _cause = takenCause;

            if(Is(name, BuildNames.When))
            {
                var condition = items ? Recall(branch) : Remember(branch);

                applies = ConditionAnswers.Both(ConditionAnswers.Not(taken), condition);
                taken = ConditionAnswers.Either(taken, condition);

                if(condition == ConditionAnswer.Undecided)
                    takenCause = _cause;
            }
            else if(Is(name, BuildNames.Otherwise))
            {
                applies = ConditionAnswers.Not(taken);
            }

            var answer = ConditionAnswers.Both(outer, applies);

            if(answer == ConditionAnswer.False)
                continue;

            if(items)
            {
                ItemsIn(file, branch.Elements(), answer);
            }
            else
            {
                PropertiesIn(file, branch.Elements(), answer);
            }
        }
    }

    private void ImportsIn(BuildFile file, XElement group, ConditionAnswer outer)
    {
        var answer = ConditionAnswers.Both(outer, Decide(group));

        if(answer == ConditionAnswer.False)
            return;

        foreach(var import in group.Elements())
        {
            if(Is(import.Name.LocalName, BuildNames.Import))
                RememberImport(file, import, answer);
        }
    }

    // an import whose condition may hold is one the analysis does not follow
    private void RememberImport(BuildFile file, XElement import, ConditionAnswer outer)
    {
        // an import of an SDK is the SDK itself, which the analysis reads as the SDK
        if(import.Attribute(BuildNames.Sdk) != null)
            return;

        if(ConditionAnswers.Both(outer, Decide(import)) == ConditionAnswer.False)
            return;

        var project = import.Attribute(BuildNames.Project);

        _imports.Add(new BuildOrigin(file.Path, "<Import Project=\"" + (project == null ? string.Empty : project.Value) + "\">"));
    }

    // the SDK infers the kind and the version of the framework from the target framework, unless a file sets both
    private void InferFramework()
    {
        var identifier = Properties.Get(BuildProperties.TargetFrameworkIdentifier);
        var version = Properties.Get(BuildProperties.TargetFrameworkVersion);

        if(IsSet(identifier) && IsSet(version))
            return;

        var framework = Properties.Get(BuildProperties.TargetFramework);
        var origin = Properties.OriginOf(BuildProperties.TargetFramework);

        if(!framework.Known || framework.Text.Length == 0)
        {
            MakeFrameworkUnknown(origin == null ? new BuildOrigin(ProjectPath(), "the target framework") : origin);
            return;
        }

        var name = TargetFrameworkName.Of(framework.Text);

        if(name == null)
        {
            MakeFrameworkUnknown(new BuildOrigin(ProjectPath(), "the framework of " + framework.Text));
            return;
        }

        Properties.Set(BuildProperties.TargetFrameworkIdentifier, name.Identifier);
        Properties.Set(BuildProperties.TargetFrameworkVersion, "v" + name.Version.ToString());
    }

    private static bool IsSet(BuildValue value)
    {
        return value.Known && value.Text.Length > 0;
    }

    private void MakeFrameworkUnknown(BuildOrigin origin)
    {
        Properties.MakeUnknown(BuildProperties.TargetFrameworkIdentifier, origin);
        Properties.MakeUnknown(BuildProperties.TargetFrameworkVersion, origin);
    }

    private string ProjectPath()
    {
        foreach(var file in _files)
        {
            if(file.Role == BuildFileRole.Project)
                return file.Path;
        }

        return _files.Count > 0 ? _files[0].Path : string.Empty;
    }

    private void ItemsOf(BuildFileRole role)
    {
        foreach(var file in _files)
        {
            if(file.Role != role || !Reads(file))
                continue;

            _cause = null;
            ItemsIn(file, file.Root.Elements(), ConditionAnswer.True);
        }
    }

    // the SDK's list is read only for a project that sets ImplicitUsings, and is added only when its own condition holds
    private void SdkItems()
    {
        var implicitUsings = Properties.Get(BuildProperties.ImplicitUsings);

        if(implicitUsings.Known && implicitUsings.Text.Length == 0)
            return;

        var sdk = _sdk();

        if(sdk.Group == null)
        {
            if(!implicitUsings.Known || BuildBooleans.IsTrue(implicitUsings.Text) || string.Equals(implicitUsings.Text, EnableWord, StringComparison.OrdinalIgnoreCase))
                _notes.Add(sdk.File, "the usings the .NET SDK adds to a project with ImplicitUsings could not be read from this file of the installed .NET, so the names they bring are not resolved.");

            return;
        }

        var sdkFile = new BuildFile(sdk.File, BuildFileRole.None, sdk.Group);

        _cause = null;

        var answer = Decide(sdk.Group);

        if(answer == ConditionAnswer.Undecided)
        {
            _notes.AddUndecided(Properties, _cause, new BuildOrigin(sdk.File, SdkUsings), "are not added");
            return;
        }

        if(answer == ConditionAnswer.True)
            ItemsInGroup(sdkFile, sdk.Group, ConditionAnswer.True);
    }

    // each element starts from the cause of the groups around it, so a note names the property of its own condition
    private void ItemsIn(BuildFile file, IEnumerable<XElement> elements, ConditionAnswer outer)
    {
        var enclosing = _cause;

        foreach(var element in elements)
        {
            var name = element.Name.LocalName;

            _cause = enclosing;

            if(Is(name, BuildNames.ItemGroup))
            {
                var answer = ConditionAnswers.Both(outer, Decide(element));

                if(answer != ConditionAnswer.False)
                    ItemsInGroup(file, element, answer);
            }
            else if(Is(name, BuildNames.Choose))
            {
                Choose(file, element, outer, true);
            }
        }
    }

    // MSBuild names item types without regard to case
    private void ItemsInGroup(BuildFile file, XElement group, ConditionAnswer answer)
    {
        var enclosing = _cause;

        foreach(var item in group.Elements())
        {
            if(!string.Equals(item.Name.LocalName, BuildNames.Using, StringComparison.OrdinalIgnoreCase))
                continue;

            _cause = enclosing;

            var effective = ConditionAnswers.Both(answer, Decide(item));

            if(effective != ConditionAnswer.False)
                Operate(file, item, effective);
        }
    }

    private void Operate(BuildFile file, XElement item, ConditionAnswer answer)
    {
        var include = item.Attribute(BuildNames.Include);
        var remove = item.Attribute(BuildNames.Remove);
        var update = item.Attribute(BuildNames.Update);

        if(include != null)
        {
            Include(file, item, include, answer);
        }
        else if(remove != null)
        {
            Remove(file, remove, answer);
        }
        else if(update != null)
        {
            Update(file, item, update, answer);
        }
    }

    private void Include(BuildFile file, XElement item, XAttribute include, ConditionAnswer answer)
    {
        var subject = Subject(file, include);

        if(answer == ConditionAnswer.Undecided)
        {
            _notes.AddUndecided(Properties, _cause, subject, NotAdded);
            return;
        }

        var names = Properties.Expand(include.Value);
        var exclude = ExpandAttribute(item, BuildNames.Exclude);
        var alias = Metadata(item, BuildNames.Alias);
        var isStatic = Metadata(item, BuildNames.Static);

        var unknown = FirstUnknown(names, exclude, alias, isStatic);

        if(unknown != null)
        {
            _notes.AddUndecided(Properties, unknown.UnknownProperty, subject, NotAdded);
            return;
        }

        var excluded = new HashSet<string>(BuildText.Parts(exclude.Text), StringComparer.OrdinalIgnoreCase);

        foreach(var name in BuildText.Parts(names.Text))
        {
            if(!excluded.Contains(name))
                _items.Add(new UsingItem(name, alias.Text, BuildBooleans.IsTrue(isStatic.Text)));
        }
    }

    private void Remove(BuildFile file, XAttribute remove, ConditionAnswer answer)
    {
        var subject = Subject(file, remove);
        var names = Properties.Expand(remove.Value);

        if(!names.Known)
        {
            _items.Clear();
            _notes.AddUndecided(Properties, names.UnknownProperty, subject, RemovesAll);
            return;
        }

        RemoveNamed(names.Text);

        if(answer == ConditionAnswer.Undecided)
            _notes.AddUndecided(Properties, _cause, subject, Applied);
    }

    // a change to the metadata of an item is made when it is known; otherwise the item it changes is removed
    private void Update(BuildFile file, XElement item, XAttribute update, ConditionAnswer answer)
    {
        var subject = Subject(file, update);
        var names = Properties.Expand(update.Value);
        var alias = Metadata(item, BuildNames.Alias);
        var isStatic = Metadata(item, BuildNames.Static);
        var unknown = FirstUnknown(names, BuildValue.Of(string.Empty), alias, isStatic);

        if(!names.Known)
        {
            _items.Clear();
            _notes.AddUndecided(Properties, names.UnknownProperty, subject, RemovesAll);
            return;
        }

        if(answer == ConditionAnswer.Undecided || unknown != null)
        {
            RemoveNamed(names.Text);
            _notes.AddUndecided(Properties, unknown == null ? _cause : unknown.UnknownProperty, subject, RemovesChanged);
            return;
        }

        var named = new HashSet<string>(BuildText.Parts(names.Text), StringComparer.OrdinalIgnoreCase);

        foreach(var existing in _items)
        {
            if(!named.Contains(existing.Include))
                continue;

            if(HasMetadata(item, BuildNames.Alias))
                existing.Alias = alias.Text;

            if(HasMetadata(item, BuildNames.Static))
                existing.IsStatic = BuildBooleans.IsTrue(isStatic.Text);
        }
    }

    // MSBuild matches the item to remove without regard to case
    private void RemoveNamed(string text)
    {
        var named = new HashSet<string>(BuildText.Parts(text), StringComparer.OrdinalIgnoreCase);

        for(var i = _items.Count - 1; i >= 0; i--)
        {
            if(named.Contains(_items[i].Include))
                _items.RemoveAt(i);
        }
    }

    private static BuildValue FirstUnknown(BuildValue names, BuildValue exclude, BuildValue alias, BuildValue isStatic)
    {
        if(!names.Known)
            return names;

        if(!exclude.Known)
            return exclude;

        if(!alias.Known)
            return alias;

        if(!isStatic.Known)
            return isStatic;

        return null;
    }

    private BuildValue ExpandAttribute(XElement item, string name)
    {
        var attribute = item.Attribute(name);

        return attribute == null ? BuildValue.Of(string.Empty) : Properties.Expand(attribute.Value);
    }

    // metadata is written as an attribute or as a child element; a child element with a condition cannot be told
    private BuildValue Metadata(XElement item, string name)
    {
        var attribute = item.Attribute(name);

        if(attribute != null)
            return Properties.Expand(attribute.Value);

        foreach(var child in item.Elements())
        {
            if(!Is(child.Name.LocalName, name))
                continue;

            if(child.Attribute(BuildNames.Condition) != null)
                return BuildValue.Unknown(null);

            return Properties.Expand(child.Value.AsSpan().Trim());
        }

        return BuildValue.Of(string.Empty);
    }

    private static bool HasMetadata(XElement item, string name)
    {
        if(item.Attribute(name) != null)
            return true;

        foreach(var child in item.Elements())
        {
            if(Is(child.Name.LocalName, name))
                return true;
        }

        return false;
    }

    private static BuildOrigin Subject(BuildFile file, XAttribute attribute)
    {
        var owner = file.Role == BuildFileRole.None ? " of the .NET SDK" : string.Empty;

        return new BuildOrigin(file.Path, "<Using " + attribute.Name.LocalName + "=\"" + attribute.Value + "\">" + owner);
    }

    private List<string> Lines()
    {
        var lines = new List<string>(_items.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach(var item in _items)
        {
            var line = item.Line();

            if(seen.Add(line))
                lines.Add(line);
        }

        return lines;
    }

    private void NoteImports()
    {
        foreach(var import in _imports)
        {
            _notes.Add(import.File, import.What + " is not followed, so the usings of the project are not read.");
        }
    }

    private ConditionAnswer Remember(XElement when)
    {
        var answer = Decide(when);

        _whens[when] = new BranchCondition(answer, answer == ConditionAnswer.Undecided ? _cause : null);

        return answer;
    }

    // the pass of the items reaches a When only where the pass of the properties reached it first
    private ConditionAnswer Recall(XElement when)
    {
        var remembered = _whens[when];

        if(remembered.Answer == ConditionAnswer.Undecided)
            _cause = remembered.UnknownProperty;

        return remembered.Answer;
    }

    private ConditionAnswer Decide(XElement element)
    {
        var condition = element.Attribute(BuildNames.Condition);

        if(condition == null)
            return ConditionAnswer.True;

        var reader = new BuildCondition(condition.Value, Properties);
        var answer = reader.Answer();

        if(answer == ConditionAnswer.Undecided)
            _cause = reader.UnknownProperty;

        return answer;
    }

    private static bool Is(string name, string expected)
    {
        return string.Equals(name, expected, StringComparison.Ordinal);
    }
}