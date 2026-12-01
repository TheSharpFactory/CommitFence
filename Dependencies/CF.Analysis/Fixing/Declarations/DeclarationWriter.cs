using System.Collections.Generic;
using CF.Core.Code;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The writer of one word for one type of declaration: the declaration is read into the model, proven, given the value, and
/// only the tokens that differ reach the file.
/// </summary>
internal sealed class DeclarationWriter : IPropertyWriter
{
    private readonly DeclarationType _type;
    private readonly IDeclarationWord _word;

    public DeclarationWriter(DeclarationType type, IDeclarationWord word)
    {
        _type = type;
        _word = word;
    }

    /// <inheritdoc />
    public string ArtifactType
    {
        get
        {
            return _type.ArtifactType;
        }
    }

    /// <inheritdoc />
    public string Property
    {
        get
        {
            return _word.Property;
        }
    }

    /// <inheritdoc />
    public ReachableValues ReachableAt(Place place, IReadOnlyList<PropertyValue> named)
    {
        if(place.Node == null)
            return ReachableValues.Refused(RunReasons.NotFoundAgain());

        var head = DeclarationHead.Open(_type, place.Node);

        if(!head.IsOpen)
            return ReachableValues.Refused(head.Reason);

        var site = new DeclarationSite(_type, place.Node, head.Model);
        var reached = new List<ReachableValue>();
        var firstReason = (string)null;
        var namedReason = (string)null;
        var namedReached = false;

        // When the rule names a value that is not reached, the reason given is the one of the first value it names; when no value is
        // reached at all, the reason of the first value that was tried.
        foreach(var candidate in _word.ValuesAt(site))
        {
            var result = DeclarationTrial.Try(head, _word, candidate.Value);
            var isNamed = IsNamed(named, candidate.Value);

            if(result.IsWritten)
            {
                reached.Add(candidate);
                namedReached = namedReached || isNamed;

                continue;
            }

            if(firstReason == null)
                firstReason = result.Reason;

            if(namedReason == null && isNamed)
                namedReason = result.Reason;
        }

        if(!namedReached && namedReason != null)
            return ReachableValues.Refused(namedReason);

        if(reached.Count == 0 && firstReason != null)
            return ReachableValues.Refused(firstReason);

        return ReachableValues.Of(reached);
    }

    /// <inheritdoc />
    public IReadOnlyList<PropertyValue> ReachableAnywhere(IReadOnlyList<PropertyValue> named)
    {
        return _word.Values;
    }

    /// <inheritdoc />
    public WriteResult Write(Place place, PropertyValue value)
    {
        if(place.Node == null)
            return WriteResult.Refused(RunReasons.NotFoundAgain());

        var head = DeclarationHead.Open(_type, place.Node);

        if(!head.IsOpen)
            return WriteResult.Refused(head.Reason);

        return DeclarationTrial.Try(head, _word, value);
    }

    private static bool IsNamed(IReadOnlyList<PropertyValue> named, PropertyValue value)
    {
        foreach(var candidate in named)
        {
            if(candidate.Equals(value))
                return true;
        }

        return false;
    }
}