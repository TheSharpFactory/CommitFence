using CF.Core.Findings;
using CF.Core.Fixes;

namespace CF.Core.Code;

/// <summary>A language's tool for fixing a finding in the private copy.</summary>
public interface IFixer
{
    /// <summary>Runs the tool for the finding, or reports why it did not run or finish.</summary>
    /// <param name="treeFolder">The root folder of the private checkout to modify.</param>
    /// <param name="finding">The finding to attempt to fix.</param>
    /// <returns>The outcome describing whether the fix succeeded or why it could not be applied.</returns>
    FixAttempt Change(string treeFolder, Finding finding);
}