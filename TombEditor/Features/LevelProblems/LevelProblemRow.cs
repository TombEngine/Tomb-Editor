#nullable enable

using TombLib.LevelData.Analysis.Checks;
using TombLib.WPF.Controls.Problems;

namespace TombEditor.Features.LevelProblems;

/// <summary>One row of the list of the level problems.</summary>
/// <param name="finding">The problem.</param>
/// <param name="severityName">How bad it is, in words.</param>
/// <param name="message">What is wrong.</param>
/// <param name="suggestion">How to fix it, or <see langword="null"/>.</param>
/// <param name="room">The room, as the lists of rooms name it, or an empty text for a problem of the whole level.</param>
/// <param name="checkName">The name of the check that found it.</param>
internal sealed class LevelProblemRow(LevelFinding finding, string severityName, string message, string? suggestion, string room, string checkName)
{
    /// <summary>Gets the problem, or <see langword="null"/> after <see cref="Forget"/>.</summary>
    public LevelFinding? Finding { get; private set; } = finding;

    /// <summary>Gets how bad the problem is.</summary>
    public LevelFindingSeverity Severity { get; } = finding.Severity;

    /// <summary>Gets the severity whose icon the row shows.</summary>
    public ProblemSeverity Icon => Severity switch
    {
        LevelFindingSeverity.Error => ProblemSeverity.Error,
        LevelFindingSeverity.Warning => ProblemSeverity.Warning,
        _ => ProblemSeverity.Information
    };

    /// <summary>Gets how bad the problem is, in words.</summary>
    public string SeverityName { get; } = severityName;

    /// <summary>Gets what is wrong.</summary>
    public string Message { get; } = message;

    /// <summary>Gets how to fix the problem, or <see langword="null"/>.</summary>
    public string? Suggestion { get; } = suggestion;

    /// <summary>Gets the room, or an empty text for a problem of the whole level.</summary>
    public string Room { get; } = room;

    /// <summary>Gets the sector in the room, or an empty text.</summary>
    public string Sector { get; } = finding.Sector is { } sector ? $"{sector.X}, {sector.Y}" : string.Empty;

    /// <summary>Gets a value by which the rows are sorted by their sectors.</summary>
    public int SectorOrder { get; } = finding.Sector is { } sector ? sector.X * 1000 + sector.Y : -1;

    /// <summary>Gets the name of the check that found the problem.</summary>
    public string CheckName { get; } = checkName;

    /// <summary>Lets go of the problem, and with it of the level. A grid keeps the cell that was clicked last, and so its row, also after it got other rows.</summary>
    public void Forget()
        => Finding = null;
}
