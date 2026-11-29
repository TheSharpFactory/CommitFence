using System.Collections.Generic;
using System.IO;
using CF.Core.Ports;
using CF.Core.Setup;
using Xunit;

namespace CF.Tests.Review.Support;

/// <summary>
/// Shared context builders, file writers, and excerpt assertions for Doctor tests.
/// </summary>
internal static class DoctorFixtures
{
    public static DoctorContext Context(RepositoryLocation repository)
    {
        return Context(repository, FixedProduct.ProgramVersion);
    }

    public static DoctorContext Context(RepositoryLocation repository, string version)
    {
        var program = Path.Combine(repository.WorkFolder, "commitfence");

        return new DoctorContext(repository)
        {
            ProgramPath = program,
            ProgramVersion = FixedProduct.ProgramVersion,
            Machine = new DoctorMachineStub(program) { Version = version },
            Git = new DoctorGitStub(repository.WorkFolder)
        };
    }

    public static DoctorExcerpt ExcerptOf(DoctorCheckResult result)
    {
        if(result.Fix == null)
            return null;

        return result.Fix.Excerpt;
    }

    public static int? ExcerptLineOf(DoctorCheckResult result)
    {
        var excerpt = ExcerptOf(result);

        if(excerpt == null)
            return null;

        return excerpt.Line;
    }

    public static DoctorExcerpt AfterMoveOf(DoctorCheckResult result)
    {
        if(result.Fix == null)
            return null;

        return result.Fix.AfterMove;
    }

    public static bool HasCopyTextAction(IReadOnlyList<DoctorAction> actions, string value)
    {
        foreach(var action in actions)
        {
            if(action.Kind == DoctorActionKind.CopyText && string.CompareOrdinal(action.Value, value) == 0)
                return true;
        }

        return false;
    }

    public static DoctorAction SingleActionOfKind(IReadOnlyList<DoctorAction> actions, DoctorActionKind kind)
    {
        var matches = new List<DoctorAction>();

        foreach(var action in actions)
        {
            if(action.Kind == kind)
                matches.Add(action);
        }

        return Assert.Single(matches);
    }

    public static List<int> MarkedLineNumbers(DoctorExcerpt excerpt)
    {
        var numbers = new List<int>();

        foreach(var line in excerpt.Lines)
        {
            if(excerpt.Marks(line.Number))
                numbers.Add(line.Number);
        }

        return numbers;
    }

    public static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text);
    }
}