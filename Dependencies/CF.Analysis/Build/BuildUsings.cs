using System;
using System.Collections.Generic;
using System.Xml;
using System.Xml.Linq;
using CF.Core.Rules;

namespace CF.Analysis.Build;

/// <summary>
/// Turns the texts of a project's build files into the global usings the SDK would write for the project, with the SDK's own
/// list read from the installed .NET, and the version of C# those texts prove: nothing is opened, nothing is built.
/// </summary>
/// <remarks>
/// Each project file in the folder is evaluated on its own, and each of its target frameworks on its own; the code gets the
/// usings every one of them gets. A project file that is not an SDK project gets none.
/// </remarks>
internal static class BuildUsings
{
    private static string KnownSdkPrefix { get; } = "Microsoft.NET.Sdk";

    /// <summary>
    /// Reads a project with the SDK of the .NET installed on this machine.
    /// </summary>
    /// <param name="folder">The full path of the project's folder; null when the code has no project.</param>
    /// <param name="files">The texts of the project's build files.</param>
    /// <returns>The project with its global usings, its language version and its notes.</returns>
    public static ProjectContext Read(string folder, IReadOnlyList<ProjectFileText> files)
    {
        return Read(folder, files, SdkUsings.Installed);
    }

    /// <summary>
    /// Reads a project with the SDK's list given.
    /// </summary>
    /// <param name="folder">The full path of the project's folder; null when the code has no project.</param>
    /// <param name="files">The texts of the project's build files.</param>
    /// <param name="sdk">Gives the SDK's own list, asked only when a file sets ImplicitUsings.</param>
    /// <returns>The project with its global usings, its language version and its notes.</returns>
    public static ProjectContext Read(string folder, IReadOnlyList<ProjectFileText> files, Func<SdkUsingList> sdk)
    {
        var notes = new BuildNotes();
        var props = (BuildFile)null;
        var targets = (BuildFile)null;
        var projects = new List<BuildFile>();
        var language = new ProjectLanguage();

        foreach(var text in files)
        {
            var role = BuildFileNames.RoleOf(text.Path);

            if(role == BuildFileRole.None)
                continue;

            var file = Parse(text, role, notes);

            if(file == null)
            {
                language.AddUnknown();
                continue;
            }

            if(role == BuildFileRole.Props)
            {
                props = file;
            }
            else if(role == BuildFileRole.Targets)
            {
                targets = file;
            }
            else
            {
                projects.Add(file);
            }
        }

        if(folder == null || projects.Count == 0)
            return new ProjectContext(folder, files, null, notes.All);

        var lines = (List<string>)null;

        foreach(var project in projects)
        {
            var ofProject = ReadProjectFile(project, new ProjectFiles(Ordered(props, project, targets), sdk), notes, language);

            lines = lines == null ? ofProject : Common(lines, ofProject);
        }

        return new ProjectContext(folder, files, lines, notes.All) { LanguageVersion = language.Oldest };
    }

    private static List<string> ReadProjectFile(BuildFile project, ProjectFiles files, BuildNotes notes, ProjectLanguage language)
    {
        var sdkName = SdkNameOf(project.Root);

        if(sdkName == null)
        {
            language.AddUnknown();
            return new List<string>();
        }

        if(!IsKnownSdk(sdkName))
        {
            language.AddUnknown();
            notes.Add(project.Path, "the SDK " + sdkName + " is not one the analysis reads, so the usings its build adds are not added.");
            return new List<string>();
        }

        return ReadFrameworks(files, notes, language);
    }

    // the order MSBuild imports them in
    private static List<BuildFile> Ordered(BuildFile props, BuildFile project, BuildFile targets)
    {
        var ordered = new List<BuildFile>(3);

        if(props != null)
            ordered.Add(props);

        ordered.Add(project);

        if(targets != null)
            ordered.Add(targets);

        return ordered;
    }

    // a project with several target frameworks is built once for each; the code gets the usings every build gets
    private static List<string> ReadFrameworks(ProjectFiles project, BuildNotes notes, ProjectLanguage language)
    {
        var first = new ProjectEvaluation(project.Files, project.Sdk, null);
        var lines = first.Run();
        var single = first.Properties.Get(BuildProperties.TargetFramework);
        var several = first.Properties.Get(BuildProperties.TargetFrameworks);

        if((single.Known && single.Text.Length > 0) || !several.Known || several.Text.Length == 0)
        {
            notes.AddAll(first.Notes);
            language.Add(first);
            return lines;
        }

        var common = (List<string>)null;

        foreach(var framework in BuildText.Parts(several.Text))
        {
            var evaluation = new ProjectEvaluation(project.Files, project.Sdk, framework);
            var ofFramework = evaluation.Run();

            notes.AddAll(evaluation.Notes);
            language.Add(evaluation);
            common = common == null ? ofFramework : Common(common, ofFramework);
        }

        return common == null ? lines : common;
    }

    private static List<string> Common(List<string> lines, List<string> other)
    {
        var kept = new HashSet<string>(other, StringComparer.Ordinal);
        var common = new List<string>(lines.Count);

        foreach(var line in lines)
        {
            if(kept.Contains(line))
                common.Add(line);
        }

        return common;
    }

    private static BuildFile Parse(ProjectFileText text, BuildFileRole role, BuildNotes notes)
    {
        try
        {
            var document = XDocument.Parse(text.Text);

            if(document.Root != null)
                return new BuildFile(text.Path, role, document.Root);
        }
        catch(XmlException)
        {
            // told below
        }

        notes.Add(text.Path, "the file is not well-formed XML, so the usings it adds are not read.");

        return null;
    }

    // the SDK of a project: its Sdk attribute, an Sdk element, or an Import of an SDK; null for a project that is no SDK project
    private static string SdkNameOf(XElement root)
    {
        var attribute = root.Attribute(BuildNames.Sdk);

        if(attribute != null && attribute.Value.Length > 0)
            return attribute.Value;

        foreach(var element in root.Elements())
        {
            var name = element.Name.LocalName;
            var named = string.Equals(name, BuildNames.Sdk, StringComparison.Ordinal) ? element.Attribute(BuildNames.Name) : null;
            var imported = string.Equals(name, BuildNames.Import, StringComparison.Ordinal) ? element.Attribute(BuildNames.Sdk) : null;

            if(named != null)
                return named.Value;

            if(imported != null)
                return imported.Value;
        }

        return null;
    }

    // Microsoft.NET.Sdk and the SDKs built on it (Web, Worker, Razor, Windows Desktop) import the SDK's own list; an SDK may
    // be written with a version after a slash, and several are separated by semicolons
    private static bool IsKnownSdk(string sdks)
    {
        foreach(var sdk in BuildText.Parts(sdks))
        {
            if(sdk.StartsWith(KnownSdkPrefix, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}