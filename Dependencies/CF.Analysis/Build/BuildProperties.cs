using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Text;

namespace CF.Analysis.Build;

/// <summary>
/// The properties of one evaluation of a project, as the elements read so far set them, and the expansion of a text with
/// them. A property no file read sets cannot be told, except the few whose value the build gives when nothing sets them.
/// </summary>
/// <remarks>
/// MSBuild names properties without regard to case, so they are kept so.
/// </remarks>
internal sealed class BuildProperties
{
    private readonly Dictionary<string, PropertyState> _values = new Dictionary<string, PropertyState>(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _global = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>The property that tells whether the SDK adds its usings.</summary>
    public static string ImplicitUsings { get; } = "ImplicitUsings";

    /// <summary>The one framework a build compiles for.</summary>
    public static string TargetFramework { get; } = "TargetFramework";

    /// <summary>The frameworks a project compiles for, one build each.</summary>
    public static string TargetFrameworks { get; } = "TargetFrameworks";

    /// <summary>The kind of framework, as the SDK infers it from the target framework.</summary>
    public static string TargetFrameworkIdentifier { get; } = "TargetFrameworkIdentifier";

    /// <summary>The version of the framework, as the SDK infers it from the target framework.</summary>
    public static string TargetFrameworkVersion { get; } = "TargetFrameworkVersion";

    /// <summary>The switch that tells whether the build imports the nearest Directory.Build.targets.</summary>
    public static string ImportDirectoryBuildTargets { get; } = "ImportDirectoryBuildTargets";

    /// <summary>The file the build imports in place of the nearest Directory.Build.targets, when a file sets it.</summary>
    public static string DirectoryBuildTargetsPath { get; } = "DirectoryBuildTargetsPath";

    /// <summary>The file the build imports before Directory.Build.targets, when a file sets it.</summary>
    public static string CustomBeforeDirectoryBuildTargets { get; } = "CustomBeforeDirectoryBuildTargets";

    /// <summary>The file the build imports after Directory.Build.targets, when a file sets it.</summary>
    public static string CustomAfterDirectoryBuildTargets { get; } = "CustomAfterDirectoryBuildTargets";

    private static string Language { get; } = "Language";

    private static string CSharp { get; } = "C#";

    private static string FunctionPrefix { get; } = "[MSBuild]::";

    // after the names it is made of
    private static readonly FrozenDictionary<string, string> _defaults = Defaults();

    /// <summary>
    /// Sets a property that no element can change, as the build of one framework of a project sets the target framework.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="text">The value.</param>
    public void SetGlobal(string name, string text)
    {
        _values[name] = new PropertyState(text, null);
        _global.Add(name);
    }

    /// <summary>
    /// Whether an element can set the property.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>False for a property set with <see cref="SetGlobal(string, string)" />.</returns>
    public bool CanSet(string name)
    {
        return !_global.Contains(name);
    }

    /// <summary>
    /// Sets a property to a known text.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="text">The value.</param>
    public void Set(string name, string text)
    {
        if(CanSet(name))
            _values[name] = new PropertyState(text, null);
    }

    /// <summary>
    /// Makes a property one that cannot be told without building, keeping where it became so.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="origin">The file and what in it cannot be told.</param>
    public void MakeUnknown(string name, BuildOrigin origin)
    {
        if(CanSet(name))
            _values[name] = new PropertyState(null, origin);
    }

    /// <summary>
    /// The value of a property.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The value; one that cannot be told, naming the property, when it is not known.</returns>
    public BuildValue Get(string name)
    {
        if(_values.TryGetValue(name, out var state))
            return state.Text == null ? BuildValue.Unknown(name) : BuildValue.Of(state.Text);

        if(_defaults.TryGetValue(name, out var fallback))
            return BuildValue.Of(fallback);

        return BuildValue.Unknown(name);
    }

    /// <summary>
    /// Where a property that cannot be told became so.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The file and what in it cannot be told; null when no file read sets the property.</returns>
    public BuildOrigin OriginOf(string name)
    {
        if(_values.TryGetValue(name, out var state))
            return state.Origin;

        return null;
    }

    /// <summary>
    /// Puts the properties into a text: each <c>$(Name)</c> by the property's value, and each version function of MSBuild by
    /// its answer.
    /// </summary>
    /// <param name="text">The text, as a build file writes it.</param>
    /// <returns>The expanded text; one that cannot be told when a property in it cannot, or when it holds another function or a list of items.</returns>
    public BuildValue Expand(ReadOnlySpan<char> text)
    {
        var expanded = new StringBuilder(text.Length);
        var at = 0;

        while(at < text.Length)
        {
            var opensGroup = at + 1 < text.Length && text[at + 1] == '(';
            var symbol = text[at];

            if(opensGroup && (symbol == '@' || symbol == '%'))
                return BuildValue.Unknown(null);

            if(!opensGroup || symbol != '$')
            {
                expanded.Append(symbol);
                at++;
                continue;
            }

            var end = BuildText.CloseOf(text, at + 1);

            if(end < 0)
                return BuildValue.Unknown(null);

            var inner = ExpandProperty(text.Slice(at + 2, end - at - 2));

            if(!inner.Known)
                return inner;

            expanded.Append(inner.Text);
            at = end + 1;
        }

        return BuildValue.Of(expanded.ToString());
    }

    private BuildValue ExpandProperty(ReadOnlySpan<char> inner)
    {
        var name = inner.Trim();

        if(BuildText.IsName(name))
            return Get(name.ToString());

        if(name.StartsWith(FunctionPrefix, StringComparison.OrdinalIgnoreCase))
            return CallFunction(name.Slice(FunctionPrefix.Length));

        return BuildValue.Unknown(null);
    }

    // only the version functions are answered; any other function cannot be told without building
    private BuildValue CallFunction(ReadOnlySpan<char> call)
    {
        var open = call.IndexOf('(');

        if(open <= 0 || call[call.Length - 1] != ')')
            return BuildValue.Unknown(null);

        var arguments = BuildText.Arguments(call.Slice(open + 1, call.Length - open - 2));

        if(arguments.Count != 2)
            return BuildValue.Unknown(null);

        var left = ExpandArgument(arguments[0]);

        if(!left.Known)
            return left;

        var right = ExpandArgument(arguments[1]);

        if(!right.Known)
            return right;

        var answer = BuildVersions.Compare(call.Slice(0, open).Trim().ToString(), left.Text, right.Text);

        return answer == null ? BuildValue.Unknown(null) : BuildValue.Of(answer);
    }

    private BuildValue ExpandArgument(string argument)
    {
        var text = argument.AsSpan().Trim();

        if(text.Length >= 2 && text[0] == '\'' && text[text.Length - 1] == '\'')
            text = text.Slice(1, text.Length - 2);

        return Expand(text);
    }

    // the values the build gives when no file sets them: the SDK adds no usings, Directory.Build.targets is imported, and the
    // project is C#
    private static FrozenDictionary<string, string> Defaults()
    {
        var defaults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        defaults.Add(ImplicitUsings, string.Empty);
        defaults.Add(ImportDirectoryBuildTargets, string.Empty);
        defaults.Add(Language, CSharp);

        return defaults.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }
}