using System.Collections.Generic;
using CF.Analysis.Fixing;
using CF.Core.Code;

namespace CF.Tests.Analysis.Fixing.Declarations;

/// <summary>
/// A writer written for a test: asked for a word of a method, it puts the line of comment it was given, indented by four spaces,
/// right before the first token of the method and declares that line.
/// </summary>
internal sealed class InsertingWriter : IPropertyWriter
{
    private readonly string _comment;

    public InsertingWriter(string property, string comment)
    {
        Property = property;
        _comment = comment;
    }

    public string ArtifactType
    {
        get
        {
            return "method";
        }
    }

    public string Property { get; }

    public ReachableValues ReachableAt(Place place, IReadOnlyList<PropertyValue> named)
    {
        return ReachableValues.Of(new List<ReachableValue> { new ReachableValue(PropertyValue.FromBoolean(true), true) });
    }

    public IReadOnlyList<PropertyValue> ReachableAnywhere(IReadOnlyList<PropertyValue> named)
    {
        return new List<PropertyValue> { PropertyValue.FromBoolean(true) };
    }

    public WriteResult Write(Place place, PropertyValue value)
    {
        var edits = new List<TextEdit> { new TextEdit(place.Node.GetFirstToken().SpanStart, 0, _comment + "\n    ") };

        return WriteResult.WrittenComment(edits, new List<string> { _comment }, null);
    }
}