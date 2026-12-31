#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.Generic;
using TombEditor.LevelProblems;
using TombLib;
using TombLib.LevelData.Analysis.Checks;
using TombLib.WPF.Controls.Problems;

namespace TombEditor.Features.LevelProblems;

/// <summary>One row of the list of the level problems: a problem, or one of the places of the problem whose row is above.</summary>
internal sealed partial class LevelProblemRow : ObservableObject
{
    private readonly string _ignoredText = string.Empty;

    [ObservableProperty] private bool _isExpanded;

    /// <summary>Whether the row shows its whole text, and how to fix the problem below it.</summary>
    [ObservableProperty] private bool _isOpen;

    /// <summary>Initializes a new instance of the <see cref="LevelProblemRow"/> class for a problem.</summary>
    /// <param name="finding">The problem.</param>
    /// <param name="severityName">How bad it is, in words.</param>
    /// <param name="message">What is wrong.</param>
    /// <param name="suggestion">How to fix it, or <see langword="null"/>.</param>
    /// <param name="room">The room, as the lists of rooms name it, or an empty text for a problem of the whole level.</param>
    /// <param name="checkName">The name of the check that found it.</param>
    /// <param name="ignored">How it is ignored, or <see langword="null"/>.</param>
    /// <param name="ignoredText">How it is ignored, in words with the note, or an empty text.</param>
    public LevelProblemRow(LevelFinding finding, string severityName, string message, string? suggestion, string room, string checkName, IgnoredFinding? ignored, string ignoredText)
        : this(finding, finding.Sector, message)
    {
        SeverityName = severityName;
        Suggestion = suggestion;
        Room = room;
        CheckName = checkName;
        HasPlaces = finding.Places.Count > 0;
        IsIgnored = ignored is not null;
        Note = ignored?.Note ?? string.Empty;
        _ignoredText = ignoredText;
        Tip = finding.Id is { } id ? ignoredText.Length == 0 ? id : id + "\n" + ignoredText : null;
        CopiedText = finding.Id is null ? message : $"{message} [{finding.Id}]{(ignoredText.Length == 0 ? string.Empty : " " + ignoredText)}";
    }

    /// <summary>Initializes a new instance of the <see cref="LevelProblemRow"/> class for a place of a problem.</summary>
    /// <param name="parent">The row of the problem, before it forgets the problem.</param>
    /// <param name="place">The place.</param>
    /// <param name="room">The room as in the row of the problem, or an empty text when it is the same one.</param>
    /// <param name="message">What is there.</param>
    public LevelProblemRow(LevelProblemRow parent, LevelFindingPlace place, string room, string message)
        : this(parent.Finding!, place.Sector, message)
    {
        Parent = parent;
        Place = place;
        Room = room;
        IsIgnored = parent.IsIgnored;
        Tip = message;
    }

    private LevelProblemRow(LevelFinding finding, VectorInt2? sector, string message)
    {
        Finding = finding;
        Severity = finding.Severity;
        Message = message;
        CopiedText = message;
        Sector = sector is { } position ? $"{position.X}, {position.Y}" : string.Empty;
        SectorOrder = sector is { } order ? order.X * 1000 + order.Y : -1;
    }

    /// <summary>Gets the problem, or <see langword="null"/> after <see cref="Forget"/>.</summary>
    public LevelFinding? Finding { get; private set; }

    /// <summary>Gets the place, or <see langword="null"/> in the row of a problem and after <see cref="Forget"/>.</summary>
    public LevelFindingPlace? Place { get; private set; }

    /// <summary>Gets the row of the problem, or <see langword="null"/> when this is one.</summary>
    public LevelProblemRow? Parent { get; }

    /// <summary>Gets whether this is the row of a place.</summary>
    public bool IsPlace => Parent is not null;

    /// <summary>Gets whether the row can be expanded to a row for each place.</summary>
    public bool HasPlaces { get; }

    /// <summary>Gets or sets the rows of the places, which are made when the row is expanded.</summary>
    public IReadOnlyList<LevelProblemRow> Places { get; set; } = [];

    /// <summary>Gets how bad the problem is.</summary>
    public LevelFindingSeverity Severity { get; }

    /// <summary>Gets the severity whose icon the row shows.</summary>
    public ProblemSeverity Icon => Severity switch
    {
        LevelFindingSeverity.Error => ProblemSeverity.Error,
        LevelFindingSeverity.Warning => ProblemSeverity.Warning,
        _ => ProblemSeverity.Information
    };

    /// <summary>Gets how bad the problem is, in words, or an empty text in the row of a place.</summary>
    public string SeverityName { get; } = string.Empty;

    /// <summary>Gets what is wrong, or what is at the place.</summary>
    public string Message { get; }

    /// <summary>Gets the text of the row in the clipboard: what is wrong with the id of the message, and how the problem is ignored.</summary>
    public string CopiedText { get; }

    /// <summary>Gets what the row says under the mouse: the id of the message, by which it can be ignored, and how it is ignored; what is at the place in the row of a place; or <see langword="null"/>.</summary>
    public string? Tip { get; }

    /// <summary>Gets whether the problem is ignored.</summary>
    public bool IsIgnored { get; }

    /// <summary>Gets why the problem is ignored, or an empty text, as in the row of a place.</summary>
    public string Note { get; } = string.Empty;

    /// <summary>Gets how to fix the problem, or <see langword="null"/>.</summary>
    public string? Suggestion { get; }

    /// <summary>Gets the room, or an empty text for a problem of the whole level and in the row of a place in the same room.</summary>
    public string Room { get; } = string.Empty;

    /// <summary>Gets the sector in the room, or an empty text.</summary>
    public string Sector { get; }

    /// <summary>Gets a value by which the rows are sorted by their sectors.</summary>
    public int SectorOrder { get; }

    /// <summary>Gets the name of the check that found the problem, or an empty text in the row of a place.</summary>
    public string CheckName { get; } = string.Empty;

    /// <summary>Lets go of the problem and its places, and with them of the level. A grid keeps the cell that was clicked last, and so its row, also after it got other rows.</summary>
    public void Forget()
    {
        Finding = null;
        Place = null;

        foreach (LevelProblemRow place in Places)
            place.Forget();

        Places = [];
    }

    /// <summary>Gets the name of the row for a screen reader.</summary>
    public override string ToString()
        => IsPlace ? $"{Room} {Sector}: {Message}".TrimStart() : _ignoredText.Length == 0 ? $"{SeverityName}: {Message}" : $"{SeverityName}: {Message} {_ignoredText}";
}
