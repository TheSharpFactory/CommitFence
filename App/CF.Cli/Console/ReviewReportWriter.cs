using CF.Cli.Commands;
using CF.Core.Review;

namespace CF.Cli.Console;

/// <summary>
/// Puts a finished review where --format and --output say: the chosen report on the console in place of the plain text,
/// or, with --output, in that file while the console keeps the plain text.
/// </summary>
internal sealed class ReviewReportWriter
{
    private readonly ReviewArguments _arguments;
    private readonly CommandEnvironment _environment;
    private readonly string _version;
    private readonly string _repositoryFolder;
    private readonly bool _countByRule;

    public ReviewReportWriter(ReviewArguments arguments, CommandEnvironment environment, string version, string repositoryFolder, bool countByRule)
    {
        _arguments = arguments;
        _environment = environment;
        _version = version;
        _repositoryFolder = repositoryFolder;
        _countByRule = countByRule;
    }

    public void Write(ReviewResult result)
    {
        if(_arguments.OutputPath == null)
        {
            WriteReport(result, _environment.Output);
            return;
        }

        new PlainTextReporter(_environment.Output, _countByRule).Write(result);
        WriteFile(result, _arguments.OutputPath);
    }

    private void WriteReport(ReviewResult result, TextWriter writer)
    {
        if(_arguments.AsSarif)
            new SarifReporter(writer, _version, SarifPaths.Of(result, _repositoryFolder, _environment)).Write(result);
        else if(_arguments.AsPrompt)
            new PromptReporter(writer).Write(result);
        else
            new PlainTextReporter(writer, _countByRule).Write(result);
    }

    private void WriteFile(ReviewResult result, string outputPath)
    {
        var report = new StringWriter();
        WriteReport(result, report);
        try
        {
            var fullPath = Path.GetFullPath(outputPath, _environment.CurrentFolder);
            var folder = Path.GetDirectoryName(fullPath);
            if(!string.IsNullOrEmpty(folder))
                Directory.CreateDirectory(folder);

            File.WriteAllText(fullPath, report.ToString());
        }
        catch(Exception exception) when(exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            _environment.Error.WriteLine($"The report could not be written to {outputPath}: {exception.Message}");
        }
    }
}
