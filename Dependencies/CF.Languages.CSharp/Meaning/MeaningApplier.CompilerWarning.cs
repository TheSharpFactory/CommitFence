using System.Collections.Generic;
using CF.Core.Code;
using CF.Languages.CSharp.Catalog.Types;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// The compiler-warning artifacts of a file: the warnings the compiler gave on it.
/// </summary>
internal sealed partial class MeaningApplier
{
    private List<Artifact> CreateCompilerWarnings(CodeFile file)
    {
        var warnings = _index.FindCompilerWarnings(file.Path);
        var artifacts = new List<Artifact>(warnings.Count);

        foreach(var warning in warnings)
        {
            var properties = new List<Property>
            {
                Text(CompilerWarningType.Id, warning.Id),
                Text(CompilerWarningType.Message, warning.Message)
            };

            artifacts.Add(new Artifact(CompilerWarningType.Name, file.Language, file.Path, warning.Span, null, properties)
            {
                CoveredRuleId = warning.Id,
                CoveredMessage = warning.Message
            });
        }

        return artifacts;
    }
}