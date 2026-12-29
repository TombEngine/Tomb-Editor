using System.Collections.Generic;
using System.Linq;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// How a build of the open level ended.
/// </summary>
/// <param name="End">How it ended.</param>
public sealed record LevelBuildOutcome(LevelBuildEnd End)
{
    /// <summary>Gets why the build failed or was refused, in the language of the user, or <see langword="null"/>.</summary>
    public string? Reason { get; init; }

    /// <summary>Gets the full path of the level file for the game, or <see langword="null"/> when the build did not start.</summary>
    public string? FileName { get; init; }

    /// <summary>Gets whether it was the fast build for a preview, which leaves out the steps that take long.</summary>
    public bool IsPreview { get; init; }

    /// <summary>Gets the lines of the log.</summary>
    public IReadOnlyList<LevelBuildMessage> Messages { get; init; } = [];

    /// <summary>Gets whether the log has warnings. A level that was built can still lack what they tell of.</summary>
    public bool HasWarnings => Messages.Any(static message => message.Kind is MessageKind.Warning);
}

/// <summary>
/// The ends of a build. Later versions can add values.
/// </summary>
public enum LevelBuildEnd
{
    /// <summary>The level was built. <see cref="LevelBuildOutcome.HasWarnings"/> tells whether something about it was noted.</summary>
    Done,

    /// <summary>The build began and an error or an extension stopped it.</summary>
    Failed,

    /// <summary>The user or the extension ended the build.</summary>
    Cancelled,

    /// <summary>The build did not begin, for example because the level names no file for it, or because another command is running. Nothing has changed.</summary>
    Refused
}

/// <summary>
/// A line of the log of a build.
/// </summary>
/// <param name="Text">The text, which is empty for a step that only moves the progress bar.</param>
/// <param name="Kind">The kind.</param>
public sealed record LevelBuildMessage(string Text, MessageKind Kind)
{
    /// <summary>Gets how much of the build is done by then, from 0 to 1, or <see langword="null"/> when the line does not tell.</summary>
    public double? Share { get; init; }
}
