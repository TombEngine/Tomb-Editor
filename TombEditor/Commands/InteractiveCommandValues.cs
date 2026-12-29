#nullable enable

using System;

namespace TombEditor.Commands;

/// <summary>
/// The values that a caller gives an interactive command, so that the command does not ask the user, or takes another number than the one in its title. Only an extension gives any
/// (<see cref="ExtensionHosting.CommandValues"/>).
/// </summary>
/// <param name="Clicks">How many steps of the step height a raise or a lowering goes.</param>
/// <param name="Step">The step height of a command that brings heights to it.</param>
/// <param name="Path">The level to open.</param>
/// <param name="Tags">The tags of the rooms to select, with spaces between them.</param>
/// <param name="AllTags">Whether a room needs all of the tags.</param>
public sealed record InteractiveCommandValues(int? Clicks = null, string? Step = null, string? Path = null, string? Tags = null, bool AllTags = false)
{
    /// <summary>Gets no values: the command runs as the menu runs it.</summary>
    public static InteractiveCommandValues None { get; } = new();

    /// <summary>Tells whether a command takes the number of clicks. Of each raise, the command of one click does.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    public static bool TakesClicks(string commandId)
        => commandId.EndsWith("1Click", StringComparison.Ordinal) || commandId.EndsWith("1ClickSmooth", StringComparison.Ordinal);

    /// <summary>Tells whether a command takes the step height.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    public static bool TakesStep(string commandId)
        => commandId is "SmoothRandomFloorUp" or "SmoothRandomFloorDown" or "SmoothRandomCeilingUp" or "SmoothRandomCeilingDown" or "SharpRandomFloorUp" or "SharpRandomFloorDown"
            or "SharpRandomCeilingUp" or "SharpRandomCeilingDown" or "RealignFloorToStepHeight" or "RealignCeilingToStepHeight" or "ConvertFloorToQuads" or "ConvertCeilingToQuads"
            or "SmoothFloor" or "SmoothCeiling" or "AverageFloor" or "AverageCeiling";

    /// <summary>Tells whether a command takes any values.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    public static bool AreTakenBy(string commandId)
        => commandId is "OpenLevel" or "SelectRoomsByTags" || TakesClicks(commandId) || TakesStep(commandId);
}
