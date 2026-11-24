using CF.Core.Ports;
using CF.Core.Setup;
using static CF.Core.Setup.DoctorTextPart;

namespace CF.Languages.CSharp.Meaning;

/// <summary>Checks the compiler analyzer shipped with the CLI installation.</summary>
internal sealed class MeaningDoctorCheck(string language, IFileSystem files)
    : DoctorCheck(language, "The meaning component matches the program", "identify the repository to check")
{
    protected override DoctorCheckResult Check(DoctorContext context)
    {
        var path = MeaningAnalyzerFile.PathBeside(Path.GetDirectoryName(context.ProgramPath) ?? string.Empty);
        var name = CodeText(Path.GetFileName(path));
        var fix = new DoctorText("Unpack the complete ", CodeText("CommitFence"), " download again, then check again.");
        if(!files.FileExists(path))
            return Fail(new DoctorText(name, " is missing from ", CodeText(path), "."), fix);

        var version = context.Machine.ReadVersion(path);
        var component = version == null ? null : ProductVersion.TryParseOwn(version);
        var program = ProductVersion.TryParseOwn(context.ProgramVersion);
        if(component == null || program == null)
            return Fail(new DoctorText("The version match between ", name, " and the program could not be verified."), fix);

        if(component.CompareTo(program) != 0)
            return Fail(new DoctorText(name, " beside the program is ", CodeText(version!), ", the program ", CodeText(context.ProgramVersion), "."), fix);

        return Pass(new DoctorText(name, " beside the program is ", CodeText(version!), "."));
    }
}
