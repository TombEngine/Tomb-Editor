#nullable enable

using System;

namespace TombEditor.Commands;

/// <summary>
/// The values that a caller gives an interactive command, so that the command does not ask the user, or takes another number than the one in its title. Only an extension gives any
/// (<see cref="ExtensionHosting.CommandValues"/>).
/// </summary>
/// <param name="Clicks">How many steps of the step height a raise or a lowering goes.</param>
/// <param name="Step">The step height of a command that brings heights to it or moves them by it.</param>
/// <param name="Path">The full path of the file to open, to import or to write.</param>
/// <param name="Tags">The tags of the rooms to select, with spaces between them.</param>
/// <param name="AllTags">Whether a room needs all of the tags.</param>
/// <param name="Corners">The corners of each sector that a raise or a lowering moves (<see cref="SectorCornerNames"/>).</param>
/// <param name="Split">The split that a raise or a lowering moves, where 1 is the floor or the ceiling itself.</param>
/// <param name="Corner">The corner of the triangle that is detached from a surface with no split (<see cref="SectorCornerNames"/>).</param>
/// <param name="Height">The height in the room that a flat surface gets.</param>
/// <param name="Overlap">Whether to merge rooms that overlap.</param>
/// <param name="Oversize">Whether to merge rooms to one that is bigger than the engine allows.</param>
/// <param name="RemovePortals">Whether to turn or mirror rooms without their portals to other rooms.</param>
/// <param name="Replace">Whether to write over a file that exists.</param>
/// <param name="Sounds">The full path of the sound catalog for an old level.</param>
/// <param name="RespectMousepatch">Whether the flyby cameras of an old level are read as with the mouse patch of the old editor.</param>
/// <param name="HalfPixelCorrection">Whether the textures of an old level get the half pixel correction.</param>
/// <param name="Preset">The name of the export settings.</param>
/// <param name="Unattended">Whether no window of the work waits for the user: one that shows the progress closes also after a failure, and what the user would be asked becomes a warning.</param>
/// <param name="Engine">The name of the engine of a new level.</param>
public sealed record InteractiveCommandValues(int? Clicks = null, string? Step = null, string? Path = null, string? Tags = null, bool AllTags = false, string? Corners = null, int? Split = null,
    string? Corner = null, int? Height = null, bool? Overlap = null, bool? Oversize = null, bool? RemovePortals = null, bool? Replace = null, string? Sounds = null, bool? RespectMousepatch = null,
    bool? HalfPixelCorrection = null, string? Preset = null, bool Unattended = false, string? Engine = null)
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

    /// <summary>Tells whether a command turns or mirrors rooms.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    public static bool TurnsRooms(string commandId)
        => commandId is "RotateRoomsClockwise" or "RotateRoomsCounterClockwise" or "MirrorRoomsX" or "MirrorRoomsZ";

    /// <summary>Tells whether a command takes any values.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    public static bool AreTakenBy(string commandId)
        => commandId is "NewLevel" or "OpenLevel" or "SaveLevelAs" or "ImportPrj" or "ExportRooms" or "ImportRooms" or "SelectRoomsByTags"
            or "DetachFloorHalves" or "DetachCeilingHalves" or "FlattenFloor" or "FlattenCeiling" or "MergeRoomsHorizontally"
            || TakesClicks(commandId) || TakesStep(commandId) || TurnsRooms(commandId);
}
