using System;
using System.Collections.Generic;
using System.Globalization;
using CF.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Exemptions;

/// <summary>
/// A file with exemptions, as one line with its tally that folds its exemptions. While a filter shows only some of the file's
/// exemptions the tally says "4 of 5 exemptions".
/// </summary>
internal sealed partial class ExemptionFileViewModel : ExemptionListItem
{
    private readonly Action<ExemptionFileViewModel> _toggled;

    public ExemptionFileViewModel(ExemptionFileParts parts)
    {
        Path = parts.File.Path;
        Rows = parts.Rows;
        ShownInFile = parts.File.Exemptions.Count;
        TotalInFile = parts.TotalInFile;
        Findings = CountFindings(parts.File.Exemptions);
        var pathSpan = Path.AsSpan();
        var slash = pathSpan.LastIndexOf('/');

        Folders = slash < 0 ? string.Empty : pathSpan.Slice(0, slash + 1).ToString();
        Name = slash < 0 ? Path : pathSpan.Slice(slash + 1).ToString();
        IsOpen = parts.StartsOpen;

        // the list is told of a change the person makes, not of how the line starts
        _toggled = parts.Toggled;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpokenName))]
    public partial bool IsOpen { get; set; }

    public string Path { get; }

    /// <summary>
    /// The folders of the path with the last separator: they stand in the quiet code type.
    /// </summary>
    public string Folders { get; }

    /// <summary>
    /// The file's name: it stands in the strong code type.
    /// </summary>
    public string Name { get; }

    public IReadOnlyList<ExemptionRowViewModel> Rows { get; }

    public int ShownInFile { get; }

    /// <summary>
    /// How many exemptions the file holds in all.
    /// </summary>
    public int TotalInFile { get; }

    private int Findings { get; }

    public bool HasFindings
    {
        get { return Findings > 0; }
    }

    public string FindingsText
    {
        get { return Findings == 1 ? "1 finding" : $"{Findings.ToString(CultureInfo.InvariantCulture)} findings"; }
    }

    public bool IsPartial
    {
        get { return ShownInFile < TotalInFile; }
    }

    /// <summary>
    /// The number of the tally, in the strong type: how many of the file's exemptions are shown.
    /// </summary>
    public string TallyNumber
    {
        get { return ShownInFile.ToString(CultureInfo.InvariantCulture); }
    }

    /// <summary>
    /// What the number counts: "exemptions", "exemption", or "of 5 exemptions" while a filter shows only some of them.
    /// </summary>
    public string TallyWords
    {
        get
        {
            var word = TotalInFile == 1 ? "exemption" : "exemptions";

            return IsPartial ? $"of {TotalInFile.ToString(CultureInfo.InvariantCulture)} {word}" : word;
        }
    }

    public string SpokenName
    {
        get
        {
            var findings = HasFindings ? $", {FindingsText}" : string.Empty;

            return $"{Path}, {TallyNumber} {TallyWords}, {(IsOpen ? "expanded" : "folded")}{findings}";
        }
    }

    [RelayCommand]
    private void Toggle()
    {
        IsOpen = !IsOpen;
    }

    partial void OnIsOpenChanged(bool value)
    {
        if(_toggled != null)
            _toggled(this);
    }

    private static int CountFindings(IReadOnlyList<ExemptionEntry> entries)
    {
        var count = 0;

        foreach(var entry in entries)
        {
            if(entry.IsFinding)
                count++;
        }

        return count;
    }
}