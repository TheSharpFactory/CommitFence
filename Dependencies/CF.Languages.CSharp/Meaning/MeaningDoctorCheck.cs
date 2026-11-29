using System.IO;
using CF.Core.Ports;
using CF.Core.Setup;
using static CF.Core.Setup.DoctorTextPart;

namespace CF.Languages.CSharp.Meaning;

/// <summary>Checks the compiler analyzer shipped with the CLI installation.</summary>
internal sealed class MeaningDoctorCheck : DoctorCheck
{
    private readonly IFileSystem _files;

    public MeaningDoctorCheck(string language, IFileSystem files)
        : base(language, "The meaning component matches the program", "identify the repository to check")
    {
        _files = files;
    }

    protected override DoctorCheckResult Check(DoctorContext context)
    {
        var configured = context.Git.ReadHookSetting(context.Repository, HookLine.PathSetting);
        var useConfigured = !string.IsNullOrWhiteSpace(configured) && _files.FileExists(configured);
        var programPath = useConfigured ? configured : context.ProgramPath;
        var programVersion = useConfigured ? context.Machine.ReadVersion(programPath) : context.ProgramVersion;
        var programDirectory = Path.GetDirectoryName(programPath);

        if(programDirectory == null)
            programDirectory = string.Empty;

        var path = MeaningAnalyzerFile.PathBeside(programDirectory);
        var name = CodeText(Path.GetFileName(path));
        var fix = new DoctorText("Unpack the complete ", CodeText("CommitFence"), " download again, then check again.");

        if(!_files.FileExists(path))
            return Fail(new DoctorText(name, " is missing from ", CodeText(path), "."), fix);

        var version = context.Machine.ReadVersion(path);
        var component = version == null ? null : ProductVersion.TryParseOwn(version);
        var program = programVersion == null ? null : ProductVersion.TryParseOwn(programVersion);

        if(component == null || program == null)
            return Fail(new DoctorText("The version match between ", name, " and the program could not be verified."), fix);

        if(component.CompareTo(program) != 0)
            return Fail(new DoctorText(name, " beside the program is ", CodeText(version), ", the program ", CodeText(programVersion), "."), fix);

        return Pass(new DoctorText(name, " beside the program is ", CodeText(version), "."));
    }
}