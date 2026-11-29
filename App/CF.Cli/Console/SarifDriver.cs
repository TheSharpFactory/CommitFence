using System.Collections.Generic;

namespace CF.Cli.Console;

internal sealed record SarifDriver
{
    public SarifDriver(string name, string version, IReadOnlyList<SarifRule> rules)
    {
        Name = name;
        Version = version;
        Rules = rules;
    }

    public string Name { get; }

    public string Version { get; }

    public IReadOnlyList<SarifRule> Rules { get; }
}