using System;
using System.Collections.Generic;
using CF.Core.Setup;

namespace CF.App.Parts;

/// <summary>Sets the name of the file apart in a setup result.</summary>
internal static class SetupMessage
{
    public static IReadOnlyList<DoctorTextPart> WithFileName(string message, string name)
    {
        var span = message.AsSpan();
        var start = span.IndexOf(name.AsSpan(), StringComparison.Ordinal);

        if(start < 0)
            return new DoctorTextPart[] { message };

        return new DoctorTextPart[]
        {
            span.Slice(0, start).ToString(),
            DoctorTextPart.CodeText(name),
            span.Slice(start + name.Length).ToString()
        };
    }
}