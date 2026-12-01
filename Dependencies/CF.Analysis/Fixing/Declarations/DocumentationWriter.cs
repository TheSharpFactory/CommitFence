using System.Collections.Generic;
using CF.Analysis.Catalog;
using CF.Analysis.Reader;
using CF.Core.Code;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The writer of a documentation word for one type of declaration: documentationPresent writes a comment where there is none,
/// and documentationComplete also adds what a comment lacks. The words write lines of comment and no token, so they do not go
/// through the proof of the head: the comment is read from the declaration, placed by the layout of the file and declared to
/// the proof of the comments.
/// </summary>
internal sealed class DocumentationWriter : IPropertyWriter
{
    private static IReadOnlyList<PropertyValue> Flags { get; } = new List<PropertyValue> { PropertyValue.FromBoolean(true) };

    private readonly DeclarationType _type;
    private readonly bool _complete;

    public DocumentationWriter(DeclarationType type, bool complete)
    {
        _type = type;
        _complete = complete;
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
            return _complete ? DocumentationCompleteness.PropertyName : CSharpNames.DocumentationPresent;
        }
    }

    /// <inheritdoc />
    public ReachableValues ReachableAt(Place place, IReadOnlyList<PropertyValue> named)
    {
        if(place.Node == null)
            return ReachableValues.Refused(RunReasons.NotFoundAgain());

        var plan = DocumentationPlans.Make(_type, place.Node, _complete);

        if(plan.Reason != null)
            return ReachableValues.Refused(plan.Reason);

        if(plan.IsNothing)
            return ReachableValues.Of(new List<ReachableValue>());

        return ReachableValues.Of(new List<ReachableValue> { new ReachableValue(Flags[0], true) });
    }

    /// <inheritdoc />
    public IReadOnlyList<PropertyValue> ReachableAnywhere(IReadOnlyList<PropertyValue> named)
    {
        return Flags;
    }

    /// <inheritdoc />
    public WriteResult Write(Place place, PropertyValue value)
    {
        if(place.Node == null)
            return WriteResult.Refused(RunReasons.NotFoundAgain());

        if(!value.Equals(Flags[0]))
            return WriteResult.Refused(DeclarationReasons.WouldTakeCommentAway());

        var plan = DocumentationPlans.Make(_type, place.Node, _complete);

        if(plan.Reason != null)
            return WriteResult.Refused(plan.Reason);

        if(plan.IsNothing)
            return WriteResult.Refused(RunReasons.ChangesNothing());

        return WriteResult.WrittenComment(plan.Edits, plan.Lines, plan.Sentence);
    }
}