using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using CF.Core.Ports;

namespace CF.Adapters.Storage;

/// <summary>The append-only history in the local data folder for a repository.</summary>
public sealed class FileReviewHistory : IReviewHistory
{
    private readonly IDataFolder _dataFolder;

    /// <summary>
    /// Creates the history.
    /// </summary>
    /// <param name="dataFolder">Names the folder of the product's own data, where the history lives.</param>
    public FileReviewHistory(IDataFolder dataFolder)
    {
        _dataFolder = dataFolder;
    }

    private static string FileName { get; } = "history.jsonl";

    /// <inheritdoc />
    public ReviewHistoryRead Read(RepositoryLocation repository)
    {
        var records = new List<ReviewRecord>();
        var unreadable = 0;
        var opened = false;

        try
        {
            using(var file = new FileStream(PathOf(repository), FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                opened = true;
                using(var reader = new StreamReader(file))
                {
                    var line = reader.ReadLine();

                    while(line != null)
                    {
                        var record = ReadLine(line);

                        if(record != null)
                        {
                            records.Add(record);
                        }
                        else
                        {
                            unreadable++;
                        }

                        line = reader.ReadLine();
                    }
                }
            }
        }
        catch(Exception exception) when(!opened && (exception is FileNotFoundException || exception is DirectoryNotFoundException))
        {
            // A repository can have no history yet.
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            return new ReviewHistoryRead(records, unreadable, exception.Message);
        }

        return new ReviewHistoryRead(records, unreadable);
    }

    /// <inheritdoc />
    public void Append(RepositoryLocation repository, ReviewRecord record)
    {
        var path = PathOf(repository);

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        using(var file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read))
        {
            var needsLineEnd = false;

            if(file.Length > 0)
            {
                file.Seek(-1, SeekOrigin.End);
                needsLineEnd = file.ReadByte() != '\n';
            }

            var json = JsonSerializer.SerializeToUtf8Bytes(record, ReviewHistoryJsonContext.Default.ReviewRecord);
            var offset = needsLineEnd ? 1 : 0;
            var line = new byte[json.Length + offset + 1];

            if(needsLineEnd)
                line[0] = (byte)'\n';

            json.CopyTo(line, offset);
            line[line.Length - 1] = (byte)'\n';
            file.Write(line);
        }
    }

    private static ReviewRecord ReadLine(string line)
    {
        try
        {
            var record = JsonSerializer.Deserialize(line, ReviewHistoryJsonContext.Default.ReviewRecord);

            if(IsValid(record))
                return record;

            return null;
        }
        catch(JsonException)
        {
            return null;
        }
    }

    private static bool IsValid(ReviewRecord record)
    {
        if(record == null || record.Format != ReviewRecord.CurrentFormat)
            return false;

        if(record.DurationMilliseconds < 0 || record.FilesReviewed < 0)
            return false;

        if(record.EndedAt == default || record.EndedAt.Offset != TimeSpan.Zero)
            return false;

        if(!Enum.IsDefined(record.Source) || !Enum.IsDefined(record.Outcome))
            return false;

        return record.Findings != null && HasValidFindings(record.Findings);
    }

    private static bool HasValidFindings(IReadOnlyList<RecordedRuleCount> findings)
    {
        foreach(var finding in findings)
        {
            if(finding == null || string.IsNullOrWhiteSpace(finding.RuleId) || finding.Count <= 0)
                return false;
        }

        return true;
    }

    private string PathOf(RepositoryLocation repository)
    {
        return Path.Combine(RepositoryDataFolder.For(_dataFolder.RootFolder, repository), FileName);
    }
}