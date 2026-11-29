using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CF.Core.Ports;
using CF.Core.Setup;
using static CF.Core.Setup.DoctorTextPart;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>Lets dotnet select the SDK, then explains the result using the repository's global.json.</summary>
internal sealed partial class SdkDoctorCheck(string language, DotnetTool dotnet, IFileSystem files)
    : DoctorCheck(language, "The .NET SDK the repository needs is installed", "find the repository's SDK settings")
{
    private static string GlobalJson { get; } = "global.json";
    private static readonly DoctorAction _download = new DoctorAction(DoctorActionKind.OpenWeb, "Open the .NET download page", "https://dotnet.microsoft.com/download");

    [GeneratedRegex(@"^(?<framework>\d+\.\d+)\.\d+(?:[-+][\w.+-]+)?$")]
    private static partial Regex SdkVersion();

    protected override DoctorCheckResult Check(DoctorContext context)
    {
        var folder = context.Repository.WorkFolder;
        var selection = new SdkCheck(dotnet).Check(folder);
        var global = FindGlobalJson(folder);

        if(global == null)
            return WithoutGlobalJson(folder, selection);

        var text = files.ReadAllText(global);
        DoctorSdkOptions sdk;

        try
        {
            sdk = JsonSerializer.Deserialize(text, DoctorGlobalJsonContext.Default.DoctorGlobalJson)?.Sdk;
        }
        catch(JsonException exception)
        {
            var line = exception.LineNumber.HasValue ? checked((int)exception.LineNumber.Value + 1) : (int?)null;

            return FromFile(new DoctorText(CodeText(GlobalJson), " could not be read: ", Message(exception)),
                new DoctorText("Correct ", CodeText(GlobalJson), ", then check again."), global, text, line, Installed(folder).LastOrDefault());
        }

        if(selection.Problem == null && SdkVersion().IsMatch(selection.Version))
        {
            var found = sdk?.Version == null
                ? new DoctorText(CodeText(GlobalJson), " does not ask for a version, so ", CodeText("dotnet"), " selects ", CodeText(selection.Version), ".")
                : new DoctorText(CodeText(GlobalJson), " asks for ", CodeText(sdk.Version), " and ", CodeText("dotnet"), " selects ", CodeText(selection.Version), ".");

            return Pass(found, selection.Version);
        }

        return MissingSelection(folder, global, text, sdk);
    }

    private DoctorCheckResult WithoutGlobalJson(string folder, SdkCheckResult selection)
    {
        var version = SdkVersion().Match(selection.Version);

        if(selection.Problem == null && version.Success)
        {
            return Pass(new DoctorText("No ", CodeText(GlobalJson), ", so the newest: ", CodeText(selection.Version), ", which builds ",
                CodeText("net" + version.Groups["framework"].Value), "."), selection.Version);
        }

        var installed = Installed(folder);

        return Fail(new DoctorText(installed.Count == 0 ? "No .NET SDK was found." : "dotnet could not select an installed .NET SDK."),
            new DoctorFix(new DoctorText("Install the .NET SDK the repository uses, then check again."), new DoctorAction[] { _download }),
            DoctorImpact.Sdk, installed.LastOrDefault());
    }

    private DoctorCheckResult MissingSelection(string folder, string global, string text, DoctorSdkOptions sdk)
    {
        var installed = Installed(folder);
        var available = installed.Count switch
        {
            0 => "no installed SDK was found.",
            1 => "this machine has " + installed[0] + " only.",
            _ => "this machine has " + string.Join(", ", installed) + "."
        };
        var requested = sdk?.Version;

        if(requested == null)
        {
            return FromFile(new DoctorText(CodeText("dotnet"), " could not select an SDK using ", CodeText(GlobalJson), "."),
                new DoctorText("Check the SDK settings in ", CodeText(GlobalJson), " and install an SDK the repository uses."), global, text, null, installed.LastOrDefault());
        }

        var policy = string.Equals(sdk?.RollForward, "disable", StringComparison.OrdinalIgnoreCase)
            ? " and does not roll forward; "
            : ", but no SDK was selected; ";
        var found = new DoctorText(CodeText(GlobalJson), " asks for ", CodeText(requested), policy, CodeText(available));
        var fix = new DoctorText("Install the .NET SDK ", CodeText(requested), ", or let ", CodeText(GlobalJson),
            " roll forward to a newer one. CommitFence does not change ", CodeText(GlobalJson), ".");
        var lines = FindSdkLines(text);

        return FromFile(found, fix, global, text, lines.Version, installed.LastOrDefault(), lines.RollForward);
    }

    private DoctorCheckResult FromFile(DoctorText found, DoctorText fix, string path, string text, int? line, string version, int? relatedLine = null)
    {
        var actions = new List<DoctorAction> { new DoctorAction(DoctorActionKind.OpenFile, "Open global.json", path, line), _download };
        var excerpt = DoctorExcerpt.Around(path, DoctorExcerpt.ReadLines(text), line, relatedLine);

        return Fail(found, new DoctorFix(fix, actions, excerpt), DoctorImpact.Sdk, version);
    }

    private string FindGlobalJson(string folder)
    {
        for(var parent = (string)folder; parent != null; parent = Path.GetDirectoryName(parent))
        {
            var path = Path.Combine(parent, GlobalJson);

            if(files.FileExists(path))
                return path;
        }

        return null;
    }

    private List<string> Installed(string folder)
    {
        var list = dotnet.Run(folder, new List<string> { "--list-sdks" }, DotnetTimeLimits.SdkQuestion);

        if(list.ExitCode != 0)
            return new List<string>();

        return list.Output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split(' ', 2)[0]).Where(version => SdkVersion().IsMatch(version)).ToList();
    }

    private static (int? Version, int? RollForward) FindSdkLines(string text)
    {
        // The SDK options were already read. Walk the same JSON to find their source locations.
        var bytes = Encoding.UTF8.GetBytes(text);
        var options = DoctorGlobalJsonContext.Default.Options;
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions
        {
            CommentHandling = options.ReadCommentHandling,
            AllowTrailingCommas = options.AllowTrailingCommas
        });

        (int? Version, int? RollForward) lines = default;

        while(reader.Read())
        {
            if(reader.TokenType != JsonTokenType.PropertyName)
                continue;

            var isSdk = reader.ValueTextEquals("sdk"u8);

            reader.Read();
            if(isSdk)
                lines = ReadSdkLines(ref reader, bytes);

            reader.Skip();
        }

        return lines;
    }

    private static (int? Version, int? RollForward) ReadSdkLines(ref Utf8JsonReader reader, byte[] bytes)
    {
        if(reader.TokenType != JsonTokenType.StartObject)
            return default;

        int? version = null;
        int? rollForward = null;

        while(reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            if(reader.ValueTextEquals("version"u8))
            {
                version = LineAt(bytes, reader.TokenStartIndex);
            }
            else if(reader.ValueTextEquals("rollForward"u8))
            {
                rollForward = LineAt(bytes, reader.TokenStartIndex);
            }

            reader.Skip();
        }

        return (version, rollForward);
    }

    private static int LineAt(byte[] bytes, long offset)
    {
        var preceding = Encoding.UTF8.GetString(bytes, 0, (int)offset).ReplaceLineEndings("\n");

        return preceding.AsSpan().Count('\n') + 1;
    }
}