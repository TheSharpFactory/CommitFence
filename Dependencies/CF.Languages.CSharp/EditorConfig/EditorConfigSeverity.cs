using System.Collections.Generic;
using System.IO;
using CF.Core.Ports;
using CF.Languages.CSharp.Toolchain;
using Microsoft.CodeAnalysis;

namespace CF.Languages.CSharp.EditorConfig;

/// <summary>Looks up the severity a diagnostic's source file gets from the repository's editor configuration.</summary>
internal sealed class EditorConfigSeverity
{
    private readonly string _treeFolder;
    private readonly IFileSystem _files;
    private readonly Dictionary<string, AnalyzerConfig> _filesByPath = new Dictionary<string, AnalyzerConfig>(ToolchainPaths.Comparer);
    private readonly Dictionary<string, AnalyzerConfigSet> _sets = new Dictionary<string, AnalyzerConfigSet>(ToolchainPaths.Comparer);

    public EditorConfigSeverity(string treeFolder, IFileSystem files)
    {
        _treeFolder = treeFolder;
        _files = files;
    }

    public string Read(string path, string ruleId)
    {
        if(path == null || Path.IsPathRooted(path))
            return null;

        var fullPath = ToolchainPaths.Combine(_treeFolder, path);
        var folder = ToolchainPaths.FolderOf(fullPath);

        if(!_sets.TryGetValue(folder, out var configs))
        {
            configs = ReadConfigs(folder);
            _sets.Add(folder, configs);
        }

        var options = configs.GetOptionsForSourcePath(fullPath).TreeOptions;

        if(!options.TryGetValue(ruleId, out var severity))
            return null;

        switch(severity)
        {
            case ReportDiagnostic.Error:
                return "error";
            case ReportDiagnostic.Warn:
                return "warning";
            case ReportDiagnostic.Info:
                return "suggestion";
            case ReportDiagnostic.Hidden:
                return "silent";
            case ReportDiagnostic.Suppress:
                return "none";
            default:
                return null;
        }
    }

    private AnalyzerConfigSet ReadConfigs(string folder)
    {
        var root = ToolchainPaths.Normalize(_treeFolder);
        var configs = new List<AnalyzerConfig>();

        for(var current = folder; ToolchainPaths.IsUnder(root, current) || current.Equals(root, ToolchainPaths.Comparison); current = ToolchainPaths.FolderOf(current))
        {
            var path = Path.Combine(current, ".editorconfig");

            if(!_filesByPath.TryGetValue(path, out var config))
            {
                config = _files.FileExists(path) ? AnalyzerConfig.Parse(_files.ReadAllText(path), path) : null;
                _filesByPath.Add(path, config);
            }

            if(config != null)
                configs.Add(config);

            if(current.Equals(root, ToolchainPaths.Comparison))
                break;
        }

        return AnalyzerConfigSet.Create(configs);
    }
}