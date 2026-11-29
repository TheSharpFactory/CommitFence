using System.Collections.Generic;
using CF.Core.Code;
using CF.Languages.CSharp.Catalog.Types;
using CF.Languages.CSharp.Reader;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// The meaning properties of a construct: what the other side of a comparison with null is, and what a member reached
/// through this is.
/// </summary>
/// <remarks>
/// Both properties are on every construct, as none when they do not apply. A null comparison and a this access that no
/// build compiled have no answer and are left out; when the builds disagree each answer is a construct of its own.
/// </remarks>
internal sealed partial class MeaningApplier
{
    private static string NotApplicable { get; } = "none";

    private List<List<Property>> FindConstructAnswers(CodeFile file, Artifact artifact)
    {
        var kind = artifact.FindProperty(ConstructType.Kind);
        var answers = new List<List<Property>>();

        if(kind == null || (kind.Value.Text != ConstructKinds.NullComparison && kind.Value.Text != ConstructKinds.ThisAccess))
        {
            answers.Add(ConstructAnswer(NotApplicable, NotApplicable));
            return answers;
        }

        var isNull = kind.Value.Text == ConstructKinds.NullComparison;

        foreach(var value in _index.FindConstructValues(file.Path, artifact.Span, kind.Value.Text))
        {
            answers.Add(isNull ? ConstructAnswer(value, NotApplicable) : ConstructAnswer(NotApplicable, value));
        }

        return answers;
    }

    private static List<Property> ConstructAnswer(string operandKind, string memberKind)
    {
        return new List<Property> { Text(ConstructType.OperandKind, operandKind), Text(ConstructType.MemberKind, memberKind) };
    }
}