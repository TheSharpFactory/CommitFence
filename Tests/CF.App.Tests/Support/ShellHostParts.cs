using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Services;

namespace CF.App.Tests.Support;

/// <summary>
/// What the main window's model is set up over in a test: the settings file's text, the rules of .editorconfig, the name of the
/// repository, the fix service, the folder the repository is made in, and the setup service.
/// </summary>
internal sealed class ShellHostParts
{
    public string Settings { get; init; } = SettingsText.Four;

    public IReadOnlyList<FileRule> FileRules { get; init; }

    public string RepositoryName { get; init; } = "invoicing";

    public IFixService Fixes { get; init; }

    public string ParentFolder { get; init; }

    public ISetupService Setup { get; init; }
}