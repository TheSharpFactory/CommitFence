using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using CF.Core.Ports;
using CF.Core.Setup;
using static CF.Core.Setup.DoctorTextPart;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>Lets dotnet select the SDK, then explains the result using the repository's global.json.</summary>
internal sealed class SdkDoctorCheck : DoctorCheck
{
    private static string GlobalJson { get; } = "global.json";
    private static readonly DoctorAction _download = new DoctorAction(DoctorActionKind.OpenWeb, "Open the .NET download page", "https://dotnet.microsoft.com/download");

    private readonly DotnetTool _dotnet;
    private readonly IFileSystem _files;

    public SdkDoctorCheck(string language, DotnetTool dotnet, IFileSystem files)
        : base(language, "The .NET SDK the repository needs is installed", "find the repository's SDK settings")
    {
        _dotnet = dotnet;
        _files = files;
    }

    protected override DoctorCheckResult Check(DoctorContext context)
    {
        var folder = context.Repository.WorkFolder;
        var selection = new SdkCheck(_dotnet).Check(folder);
        var global = FindGlobalJson(folder);

        if(global == null)
            return WithoutGlobalJson(folder, selection);

        var text = _files.ReadAllText(global);
        DoctorSdkOptions sdk;

        try
        {
            var parsed = JsonSerializer.Deserialize(text, DoctorGlobalJsonContext.Default.DoctorGlobalJson);

            sdk = parsed != null ? parsed.Sdk : null;
        }
        catch(JsonException exception)
        {
            var line = exception.LineNumber.HasValue ? checked((int)exception.LineNumber.Value + 1) : (int?)null;

            return FromFile(new GlobalJsonFailure
            {
                Found = new DoctorText(CodeText(GlobalJson), " could not be read: ", Message(exception)),
                Fix = new DoctorText("Correct ", CodeText(GlobalJson), ", then check again."),
                Path = global,
                Text = text,
                Line = line,
                Version = LastOrNull(Installed(folder))
            });
        }

        if(selection.Problem == null && !ReadFramework(selection.Version).IsEmpty)
        {
            var found = sdk == null || sdk.Version == null
                ? new DoctorText(CodeText(GlobalJson), " does not ask for a version, so ", CodeText("dotnet"), " selects ", CodeText(selection.Version), ".")
                : new DoctorText(CodeText(GlobalJson), " asks for ", CodeText(sdk.Version), " and ", CodeText("dotnet"), " selects ", CodeText(selection.Version), ".");

            return Pass(found, selection.Version);
        }

        return MissingSelection(folder, global, text, sdk);
    }

    private DoctorCheckResult WithoutGlobalJson(string folder, SdkCheckResult selection)
    {
        var framework = ReadFramework(selection.Version);

        if(selection.Problem == null && !framework.IsEmpty)
        {
            return Pass(new DoctorText("No ", CodeText(GlobalJson), ", so the newest: ", CodeText(selection.Version), ", which provides the reference assemblies of ",
                CodeText("net" + framework.ToString()), "."), selection.Version);
        }

        var installed = Installed(folder);

        return Fail(new DoctorText(installed.Count == 0 ? "No .NET SDK was found." : "dotnet could not select an installed .NET SDK."),
            new DoctorFix(new DoctorText("Install the .NET SDK the repository uses, then check again."), new DoctorAction[] { _download }),
            DoctorImpact.Sdk, LastOrNull(installed));
    }

    private DoctorCheckResult MissingSelection(string folder, string global, string text, DoctorSdkOptions sdk)
    {
        var installed = Installed(folder);
        var available = DescribeInstalled(installed);
        var requested = sdk != null ? sdk.Version : null;

        if(requested == null)
        {
            return FromFile(new GlobalJsonFailure
            {
                Found = new DoctorText(CodeText("dotnet"), " could not select an SDK using ", CodeText(GlobalJson), "."),
                Fix = new DoctorText("Check the SDK settings in ", CodeText(GlobalJson), " and install an SDK the repository uses."),
                Path = global,
                Text = text,
                Version = LastOrNull(installed)
            });
        }

        var rollForward = sdk != null ? sdk.RollForward : null;
        var policy = string.Equals(rollForward, "disable", StringComparison.OrdinalIgnoreCase)
            ? " and does not roll forward; "
            : ", but no SDK was selected; ";
        var found = new DoctorText(CodeText(GlobalJson), " asks for ", CodeText(requested), policy, CodeText(available));
        var fix = new DoctorText("Install the .NET SDK ", CodeText(requested), ", or let ", CodeText(GlobalJson),
            " roll forward to a newer one. CommitFence does not change ", CodeText(GlobalJson), ".");
        var lines = FindSdkLines(text);

        return FromFile(new GlobalJsonFailure
        {
            Found = found,
            Fix = fix,
            Path = global,
            Text = text,
            Line = lines.Version,
            Version = LastOrNull(installed),
            RelatedLine = lines.RollForward
        });
    }

    private static string DescribeInstalled(List<string> installed)
    {
        switch(installed.Count)
        {
            case 0:
                return "no installed SDK was found.";
            case 1:
                return "this machine has " + installed[0] + " only.";
            default:
                return "this machine has " + string.Join(", ", installed) + ".";
        }
    }

    private static string LastOrNull(List<string> values)
    {
        return values.Count == 0 ? null : values[values.Count - 1];
    }

    private DoctorCheckResult FromFile(GlobalJsonFailure failure)
    {
        var actions = new List<DoctorAction> { new DoctorAction(DoctorActionKind.OpenFile, "Open global.json", failure.Path, failure.Line), _download };
        var excerpt = DoctorExcerpt.Around(failure.Path, DoctorExcerpt.ReadLines(failure.Text), failure.Line, failure.RelatedLine);

        return Fail(failure.Found, new DoctorFix(failure.Fix, actions, excerpt), DoctorImpact.Sdk, failure.Version);
    }

    private string FindGlobalJson(string folder)
    {
        for(var parent = (string)folder; parent != null; parent = Path.GetDirectoryName(parent))
        {
            var path = Path.Combine(parent, GlobalJson);

            if(_files.FileExists(path))
                return path;
        }

        return null;
    }

    private List<string> Installed(string folder)
    {
        var list = _dotnet.Run(folder, new List<string> { "--list-sdks" }, DotnetTimeLimits.SdkQuestion);

        if(list.ExitCode != 0)
            return new List<string>();

        var versions = new List<string>();
        var remaining = list.Output.AsSpan();

        while(remaining.Length > 0)
        {
            var end = remaining.IndexOf('\n');
            var raw = end < 0 ? remaining : remaining.Slice(0, end);

            remaining = end < 0 ? ReadOnlySpan<char>.Empty : remaining.Slice(end + 1);

            var line = raw.Trim();

            if(line.IsEmpty)
                continue;

            var space = line.IndexOf(' ');
            var token = space < 0 ? line : line.Slice(0, space);

            if(!ReadFramework(token).IsEmpty)
                versions.Add(token.ToString());
        }

        return versions;
    }

    private static ReadOnlySpan<char> ReadFramework(ReadOnlySpan<char> version)
    {
        var start = 0;

        for(var i = 0; i < 2; i++)
        {
            var end = ReadDigits(version, start);

            if(end == start || end == version.Length || version[end] != '.')
                return ReadOnlySpan<char>.Empty;

            start = end + 1;
        }

        var patchEnd = ReadDigits(version, start);

        if(patchEnd == start || !IsVersionSuffix(version.Slice(patchEnd)))
            return ReadOnlySpan<char>.Empty;

        return version.Slice(0, start - 1);
    }

    private static int ReadDigits(ReadOnlySpan<char> version, int start)
    {
        var end = start;

        while(end < version.Length && char.IsDigit(version[end]))
        {
            end++;
        }

        return end;
    }

    private static bool IsVersionSuffix(ReadOnlySpan<char> suffix)
    {
        if(suffix.IsEmpty)
            return true;

        if(suffix.Length == 1 || (suffix[0] != '-' && suffix[0] != '+'))
            return false;

        for(var i = 1; i < suffix.Length; i++)
        {
            var character = suffix[i];

            if(!char.IsLetterOrDigit(character) && !"_.+-".Contains(character))
                return false;
        }

        return true;
    }

    private static GlobalJsonLines FindSdkLines(string text)
    {
        // The SDK options were already read. Walk the same JSON to find their source locations.
        var bytes = Encoding.UTF8.GetBytes(text);
        var options = DoctorGlobalJsonContext.Default.Options;
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions
        {
            CommentHandling = options.ReadCommentHandling,
            AllowTrailingCommas = options.AllowTrailingCommas
        });
        var lines = GlobalJsonLines.Empty;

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

    private static GlobalJsonLines ReadSdkLines(ref Utf8JsonReader reader, byte[] bytes)
    {
        if(reader.TokenType != JsonTokenType.StartObject)
            return GlobalJsonLines.Empty;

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

        return new GlobalJsonLines(version, rollForward);
    }

    private static int LineAt(byte[] bytes, long offset)
    {
        var preceding = Encoding.UTF8.GetString(bytes, 0, (int)offset).ReplaceLineEndings("\n");

        return preceding.AsSpan().Count('\n') + 1;
    }
}