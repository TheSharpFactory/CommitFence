using System.Collections.Generic;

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

        return new WriterCatalog(writers, plainForms);
    }
}