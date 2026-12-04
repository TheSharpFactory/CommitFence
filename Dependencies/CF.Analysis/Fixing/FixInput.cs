using System;
using System.Collections.Generic;
using CF.Core.Rules;

namespace CF.Analysis.Fixing;

/// <summary>
/// What one fix is asked: the text and how it is read, the rule, what to leave alone, and the writers to use.
/// </summary>
internal sealed class FixInput
{
    /// <summary>The text to fix.</summary>
    public string Text { get; init; }

    /// <summary>The full path of the file the text is read as, only a name; nothing for a fragment.</summary>
    public string FilePath { get; init; }

    /// <summary>The full path of the folder of the project the file belongs to; nothing when it is not known.</summary>
    public string ProjectFolder { get; init; }

    /// <summary>The global usings the build of the file's project adds, each one line of C#; none for a fragment or code with no project.</summary>
    public IReadOnlyList<string> GlobalUsings { get; init; } = Array.Empty<string>();

    /// <summary>True when the text is a fragment of code: statements or one member on their own may stand for a file.</summary>
    public bool IsFragment { get; init; }

    /// <summary>The rule to fix for.</summary>
    public RuleDefinition Rule { get; init; }

    /// <summary>The lines, counted from 1 in the original text, that the fix leaves alone.</summary>
    public IReadOnlyList<int> LinesToLeaveAlone { get; init; }

    /// <summary>The other active rules, which the fix must not break.</summary>
    public IReadOnlyList<RuleDefinition> ActiveRules { get; init; }

    /// <summary>The writers and plain forms the fix asks.</summary>
    public WriterCatalog Writers { get; init; }
}