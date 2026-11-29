using System;
using System.Collections.Generic;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Meaning.Support;

/// <summary>
/// The build of the two projects of the structure review: Good breaks a layer direction and closes its log, Bad has
/// facts and no closing entry.
/// </summary>
internal sealed class StructureBuildAnswer
{
    private readonly string _tree;

    public StructureBuildAnswer(string tree)
    {
        _tree = tree;
    }

    public BuildAnswer Answer(BuildCall call)
    {
        var isGood = string.CompareOrdinal(call.Project, "Good") == 0;
        var sources = isGood
            ? new Dictionary<string, string>(StringComparer.Ordinal) { ["Good/Secret.cs"] = "namespace Shop.Infrastructure;\n\npublic class Secret\n{\n    public int Value()\n    {\n        return 1;\n    }\n}\n", ["Good/Report.cs"] = "namespace Shop.Reports;\n\npublic class Report\n{\n    public int Run()\n    {\n        return new Shop.Infrastructure.Secret().Value();\n    }\n}\n" }
            : new Dictionary<string, string>(StringComparer.Ordinal) { ["Bad/Other.cs"] = "namespace Shop.Other;\n\npublic class Other\n{\n    public int Value()\n    {\n        return 2;\n    }\n}\n" };
        var analysis = MeaningCompiler.Analyze(call.Project, _tree, sources);

        Assert.NotEmpty(analysis.Facts);

        return new BuildAnswer(0, analysis.LogText(isGood));
    }
}