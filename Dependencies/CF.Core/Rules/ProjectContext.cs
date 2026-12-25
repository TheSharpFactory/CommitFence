using System;
using System.Collections.Generic;

namespace CF.Core.Rules;

/// <summary>
/// What the analysis of a language knows of the project some code belongs to, read from the texts of the project's own
/// files with no build: the project's folder, the texts it was read from, the directives the build adds to every file of
/// the project, and what could not be told.
/// </summary>
/// <remarks>
/// It is made by <see cref="ICodeAnalysis.ReadProject(string, IReadOnlyList{ProjectFileText})" /> and given back to every
/// analysis of the project's code. The directives are written in the language, for the analysis alone.
/// </remarks>
public sealed class ProjectContext
{
    /// <summary>
    /// Creates what is known of a project.
    /// </summary>
    /// <param name="folder">The full path of the folder that holds the project file; null when the code has no project.</param>
    /// <param name="files">The texts the project was read from; null for none.</param>
    /// <param name="directives">The directives the build adds to every file of the project, in the language; null for none.</param>
    /// <param name="notes">What the reading could not tell; null for nothing.</param>
    public ProjectContext(string folder, IReadOnlyList<ProjectFileText> files, IReadOnlyList<string> directives, IReadOnlyList<ProjectNote> notes)
    {
        Folder = folder;
        Files = files == null ? Array.Empty<ProjectFileText>() : files;
        Directives = directives == null ? Array.Empty<string>() : directives;
        Notes = notes == null ? Array.Empty<ProjectNote>() : notes;
    }

    /// <summary>
    /// The full path of the folder that holds the project file; null when the code has no project.
    /// </summary>
    public string Folder { get; }

    /// <summary>
    /// The texts the project was read from: its project files and the nearest files at or above its folder that the build
    /// of every project below them reads.
    /// </summary>
    public IReadOnlyList<ProjectFileText> Files { get; }

    /// <summary>
    /// The directives the build adds to every file of the project, each one line of code of the language.
    /// </summary>
    public IReadOnlyList<string> Directives { get; }

    /// <summary>
    /// What the reading could not tell, and what the analysis did instead.
    /// </summary>
    public IReadOnlyList<ProjectNote> Notes { get; }

    /// <summary>
    /// The oldest version of the language any build of the project compiles its code as, such as 10.0; null when the texts
    /// do not prove one, as for code with no project. A check that proposes newer syntax makes no proposal without it.
    /// </summary>
    public Version LanguageVersion { get; init; }

    /// <summary>
    /// The folders the analysis of a folder leaves out: none of their files is read, project files and shared build files
    /// included. Null, as it is when the project is read, leaves nothing out. Only the analysis of a folder reads it.
    /// </summary>
    public FolderExclusions Exclusions { get; private init; }

    /// <summary>
    /// A copy of this project that leaves out the folders given, with everything else the same.
    /// </summary>
    /// <param name="exclusions">The folders to leave out; null leaves nothing out.</param>
    /// <returns>The new project; this one is not changed.</returns>
    public ProjectContext WithExclusions(FolderExclusions exclusions)
    {
        return new ProjectContext(Folder, Files, Directives, Notes) { LanguageVersion = LanguageVersion, Exclusions = exclusions };
    }
}