using System.Collections.Generic;
using CF.Core.Code;
using Microsoft.CodeAnalysis;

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

        var noAccess = NoAccessAllowed(place.Node, named);

        if(noAccess != null)
            return ReachableValues.Refused(noAccess);

        var head = DeclarationHead.Open(_type, place.Node);

        if(!head.IsOpen)
            return ReachableValues.Refused(head.Reason);

        var site = new DeclarationSite(_type, place.Node, head.Model);
        var reached = new List<ReachableValue>();
        var firstReason = (string)null;
        var namedReason = (string)null;
        var namedReached = false;

        // A value that cannot be written is not among the reached ones. The reason of the first value the rule names is given when
        // none it names is reached and the rule names a value to change to, not only the one the place has; when no value is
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

        if(!namedReached && namedReason != null && !NamesCurrent(place, named))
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

        var noAccess = NoAccessAllowed(place.Node, new PropertyValue[] { value });

        if(noAccess != null)
            return WriteResult.Refused(noAccess);

        var head = DeclarationHead.Open(_type, place.Node);

        if(!head.IsOpen)
            return WriteResult.Refused(head.Reason);

        return DeclarationTrial.Try(head, _word, value);
    }

    // A value that writes an access modifier where the language allows none is not written, and the sentence says why; this is
    // known from the place alone, before the declaration is read into the model.
    private string NoAccessAllowed(SyntaxNode node, IReadOnlyList<PropertyValue> values)
    {
        if(!_word.WritesAccess(values))
            return null;

        return OnSight.AccessForbidden(_type, node);
    }

    // A rule that names the value the place has now names it in its where, which describes the place: the values it names are then
    // not the ones it wants to change to.
    private bool NamesCurrent(Place place, IReadOnlyList<PropertyValue> named)
    {
        if(place.Artifact == null)
            return false;

        var current = place.Artifact.FindProperty(_word.Property);

        return current != null && IsNamed(named, current.Value);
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