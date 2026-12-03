using System;
using System.Collections.Generic;
using CF.Analysis.Fixing;
using CF.Core.Code;

namespace CF.Tests.Analysis.Fixing.Declarations;

/// <summary>
/// A writer written for a test: asked for the documentation of a method, it puts the text it was given right before the first
/// token of the method, may change a word anywhere in the file, and declares the lines of comment it was told to declare,
/// whatever it really did.
/// </summary>
internal sealed class CommentLinesWriter : IPropertyWriter
{
    private readonly string _inserted;
    private readonly IReadOnlyList<string> _declared;
    private readonly string _oldWord;
    private readonly string _newWord;

    public CommentLinesWriter(string inserted, IReadOnlyList<string> declared, string oldWord, string newWord)
    {
        _inserted = inserted;
        _declared = declared;
        _oldWord = oldWord;
        _newWord = newWord;
    }

    public string ArtifactType
    {
        get
        {
            return "method";
        }
    }

    public string Property
    {
        get
        {
            return "documentationPresent";
        }
    }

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
        var edits = new List<TextEdit> { new TextEdit(place.Node.GetFirstToken().SpanStart, 0, _inserted) };

        if(_oldWord != null)
            edits.Add(new TextEdit(place.Text.AsSpan().IndexOf(_oldWord.AsSpan(), StringComparison.Ordinal), _oldWord.Length, _newWord));

        return WriteResult.WrittenComment(edits, _declared, null);
    }
}