using CF.Analysis.Reader;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// Writes a local declaration of several variables as one declaration for each variable. The variables of a for, a using and a
/// fixed statement are not a local declaration, and stay as they are.
/// </summary>
internal sealed class MultipleVariablesForm : IPlainForm
{
    /// <inheritdoc />
    public string Kind { get; } = ConstructKinds.MultipleVariables;

    /// <inheritdoc />
    public WriteResult WriteWithout(Place place)
    {
        var declaration = place.Node as LocalDeclarationStatementSyntax;

        if(declaration == null)
            return WriteResult.Refused(RunReasons.NotFoundAgain());

        if(declaration.Declaration.Variables.Count < 2)
            return WriteResult.Refused(RunReasons.NotFoundAgain());

        return new VariableSplitting(declaration, declaration.Declaration).Write();
    }
}