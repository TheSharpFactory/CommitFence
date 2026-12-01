using System.Collections.Generic;
using CF.Analysis.Fixing.Declarations;

namespace CF.Analysis.Fixing;

/// <summary>
/// The writers and plain forms of the product: one line for each.
/// </summary>
internal static class ProductWriters
{
    /// <summary>The catalog the product fixes with.</summary>
    public static WriterCatalog Catalog { get; } = Create();

    private static WriterCatalog Create()
    {
        var writers = new List<IPropertyWriter>();
        var plainForms = new List<IPlainForm>();

        writers.Add(new BlankLineWriter());
        writers.Add(new IfBracesWriter());
        writers.Add(new LoopBracesWriter());
        writers.Add(new ElseBodyWriter());
        writers.Add(new LineEndingsWriter());
        writers.Add(new FieldVariablesWriter());

        plainForms.Add(new MultipleVariablesForm());
        plainForms.Add(new InlineAttributeForm());
        plainForms.Add(new DocBelowAttributeForm());

        writers.Add(new UsageNameWriter());
        plainForms.Add(new ThisAccessForm());
        plainForms.Add(new TargetTypedNewForm());
        plainForms.Add(new NullComparisonForm());
        writers.Add(new CounterWriter());

        writers.AddRange(DeclarationWriters.Create());

        return new WriterCatalog(writers, plainForms);
    }
}