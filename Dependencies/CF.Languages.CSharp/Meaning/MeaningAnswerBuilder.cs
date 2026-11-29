using System;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Collections;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// Joins the facts of every project and framework that answered into the answers for the tree.
/// </summary>
/// <remarks>
/// The same file compiled for two frameworks, or into two projects, says the same thing twice: a declaration is kept
/// once for each assembly (the same linked file in two projects is two types), and a use is kept once with all its
/// places. A project sees the types of the projects it references only as a library, so the file that declares such a
/// type is found from the declarations of the project that compiled it.
/// </remarks>
internal static class MeaningAnswerBuilder
{
    private static string LanguageId { get; } = "csharp";

    private static readonly string[] _typeKinds = { "class", "struct", "record", "interface", "enum", "delegate" };

    public static MeaningAnswers Build(IReadOnlyList<UnitFacts> units, IReadOnlyList<string> gaps, IReadOnlyList<string> failedBuilds, IReadOnlyList<string> treeAssemblies)
    {
        var declarationKeys = new HashSet<string>(StringComparer.Ordinal);
        var declarations = new List<MeaningDeclaration>();
        var useIndices = new Dictionary<string, int>(StringComparer.Ordinal);
        var uses = new List<MeaningUse>();

        foreach(var unit in units)
        {
            foreach(var declaration in unit.Declarations)
            {
                if(declarationKeys.Add(DeclarationKey(declaration)))
                    declarations.Add(declaration);
            }

            foreach(var use in unit.Uses)
            {
                AddUse(useIndices, uses, use);
            }
        }

        var files = FindTypeFiles(declarations);
        var parts = DistinctParts(units);
        var resolvedUses = new List<MeaningUse>(uses.Count);

        foreach(var use in uses)
        {
            resolvedUses.Add(WithTypeFile(use, files));
        }

        var answers = new MeaningAnswers
        {
            Language = LanguageId,
            Declarations = declarations,
            Uses = resolvedUses,
            Parts = parts,
            Gaps = gaps,
            FailedBuilds = failedBuilds,
            TreeAssemblies = treeAssemblies
        };

        SwitchFacts.Keep(answers, new SwitchFacts(units));
        ConstructFacts.Keep(answers, new ConstructFacts(units));
        ConstFieldFacts.Keep(answers, new ConstFieldFacts(units));
        CompilerWarningFacts.Keep(answers, new CompilerWarningFacts(units));
        var projectFacts = ProjectFacts.CaptureFor(units);

        if(projectFacts != null)
            ProjectFacts.Keep(answers, projectFacts);

        return answers;
    }

    private static List<string> DistinctParts(IReadOnlyList<UnitFacts> units)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var parts = new List<string>();

        foreach(var unit in units)
        {
            if(seen.Add(unit.PartKey))
                parts.Add(unit.PartKey);
        }

        return parts;
    }

    private static string DeclarationKey(MeaningDeclaration declaration)
    {
        return string.Join("\u001f", declaration.Assembly, declaration.File, declaration.Start.Line, declaration.Start.Column, declaration.Kind);
    }

    private static Dictionary<string, string> FindTypeFiles(List<MeaningDeclaration> declarations)
    {
        var types = new List<MeaningDeclaration>();

        foreach(var candidate in declarations)
        {
            if(IsTypeKind(candidate.Kind))
                types.Add(candidate);
        }

        StableSort.Sort(types, CompareByFile);

        var files = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach(var declaration in types)
        {
            files.TryAdd(TypeKey(declaration.Assembly, declaration.Name), declaration.File);
        }

        return files;
    }

    private static bool IsTypeKind(string kind)
    {
        foreach(var typeKind in _typeKinds)
        {
            if(string.CompareOrdinal(typeKind, kind) == 0)
                return true;
        }

        return false;
    }

    private static int CompareByFile(MeaningDeclaration left, MeaningDeclaration right)
    {
        return string.CompareOrdinal(left.File, right.File);
    }

    private static string TypeKey(string assembly, string typeName)
    {
        return assembly + "\u001f" + typeName;
    }

    private static MeaningUse WithTypeFile(MeaningUse use, Dictionary<string, string> files)
    {
        if(use.UsedFile.Length > 0 || !files.TryGetValue(TypeKey(use.UsedAssembly, use.UsedType), out var file))
            return use;

        return new MeaningUse
        {
            File = use.File,
            Member = use.Member,
            MemberNamespace = use.MemberNamespace,
            MemberAssembly = use.MemberAssembly,
            Used = use.Used,
            UsedType = use.UsedType,
            UsedNamespace = use.UsedNamespace,
            UsedAssembly = use.UsedAssembly,
            UsedFile = file,
            Places = use.Places
        };
    }

    /// <summary>
    /// What a unit knows of an occurrence, so that of two units that found it at the same place the one that knows more is
    /// kept: its written name, then that it is a call.
    /// </summary>
    private static int KnownDetails(SourcePoint place)
    {
        return (WrittenUseNames.Has(place) ? 2 : 0) + (UseDetails.IsCall(place) ? 1 : 0);
    }

    private static void AddUse(Dictionary<string, int> useIndices, List<MeaningUse> uses, MeaningUse use)
    {
        var key = string.Join("\u001f", use.File, use.Member, use.Used, use.UsedType, use.UsedAssembly, use.MemberAssembly);

        if(!useIndices.TryGetValue(key, out var existingIndex))
        {
            useIndices[key] = uses.Count;
            uses.Add(use);
            return;
        }

        var known = uses[existingIndex];
        var places = MergePlaces(known.Places, use.Places);

        uses[existingIndex] = new MeaningUse
        {
            File = known.File,
            Member = known.Member,
            MemberNamespace = known.MemberNamespace,
            MemberAssembly = known.MemberAssembly,
            Used = known.Used,
            UsedType = known.UsedType,
            UsedNamespace = known.UsedNamespace,
            UsedAssembly = known.UsedAssembly,
            UsedFile = known.UsedFile,
            Places = places
        };
    }

    private static List<SourcePoint> MergePlaces(IReadOnlyList<SourcePoint> knownPlaces, IReadOnlyList<SourcePoint> addedPlaces)
    {
        var indexByLocation = new Dictionary<LineColumn, int>();
        var merged = new List<SourcePoint>(knownPlaces.Count + addedPlaces.Count);

        AddPlaces(indexByLocation, merged, knownPlaces);
        AddPlaces(indexByLocation, merged, addedPlaces);
        StableSort.Sort(merged, CompareByPosition);

        return merged;
    }

    private static void AddPlaces(Dictionary<LineColumn, int> indexByLocation, List<SourcePoint> merged, IReadOnlyList<SourcePoint> places)
    {
        foreach(var place in places)
        {
            var location = new LineColumn(place.Line, place.Column);

            if(!indexByLocation.TryGetValue(location, out var existingIndex))
            {
                indexByLocation[location] = merged.Count;
                merged.Add(place);
            }
            else if(KnownDetails(place) > KnownDetails(merged[existingIndex]))
            {
                merged[existingIndex] = place;
            }
        }
    }

    private static int CompareByPosition(SourcePoint left, SourcePoint right)
    {
        var byLine = left.Line.CompareTo(right.Line);

        if(byLine != 0)
            return byLine;

        return left.Column.CompareTo(right.Column);
    }
}