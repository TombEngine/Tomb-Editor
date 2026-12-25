#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.TextViews;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombLib.LevelData.Analysis.Seams;

/// <summary>Writes the message and the suggested fix of a <see cref="SeamFinding"/>, with heights in clicks of 256 units relative to the room of the finding.</summary>
internal static class SeamText
{
    // The most neighbouring sectors that a fix names; the rest are counted.
    private const int MaxNamedSectors = 4;

    /// <summary>Writes what is wrong.</summary>
    /// <param name="finding">The finding.</param>
    /// <returns>The message.</returns>
    public static string Message(SeamFinding finding)
    {
        string across = finding.IsAcrossPortal ? " (a room beyond a portal meets it there)" : string.Empty;

        return $"The {FaceName(finding.Face)} face of sector ({finding.Sector.X}, {finding.Sector.Y}) in room {finding.Room.Name} runs in one piece from "
            + $"{ClickText.Format(finding.Bottom)} to {Clicks([finding.Top])} at its {CornerName(finding.Corner)} corner, where other faces have a corner at "
            + $"{Clicks(finding.Heights)}{across}. With vertex lighting the light jumps along that edge, and the edge can show a crack.";
    }

    /// <summary>Writes how to fix it.</summary>
    /// <param name="finding">The finding.</param>
    /// <returns>The suggested fix.</returns>
    public static string Fix(SeamFinding finding)
    {
        string sector = $"sector ({finding.Sector.X}, {finding.Sector.Y})";
        string heights = Clicks(finding.Heights);
        string corner = $"{CornerName(finding.Corner)} corner (arrow {ArrowName(finding.Corner)} of geometry.raise)";

        string subdivide = finding.Face switch
        {
            _ when finding.Face.IsReverseDiagonal() =>
                $"Move an end of the diagonal step of the {(finding.Face.IsFloorWall() ? "floor" : "ceiling")} of {sector} at its {corner} to {heights}, so this wall ends there",
            _ when finding.Face.IsFloorWall() =>
                $"Add a floor subdivision (a free floor split, floor2 to floor9) to {sector} with its {corner} at {heights}, so this wall gets a corner there",
            _ when finding.Face.IsCeilingWall() =>
                $"Add a ceiling subdivision (a free ceiling split, ceiling2 to ceiling9) to {sector} with its {corner} at {heights}, so this wall gets a corner there",
            _ => $"Move the floor (qa) or the ceiling (ws) of {sector} at its {corner} to {heights}, so this wall is split there"
        };

        return $"{subdivide}; or match the neighbouring heights: change the corners of {NeighbourSectors(finding)} at {heights} to "
            + $"{ClickText.Format(finding.Bottom)} or {Clicks([finding.Top])}, so they meet the ends of this edge.";
    }

    /// <summary>Writes a face id as the commands take it, for example <c>wall_PositiveX_QA</c>.</summary>
    /// <param name="face">The face.</param>
    /// <returns>The name.</returns>
    public static string FaceName(SectorFace face)
        => Camel(face.ToString());

    // Writes a corner as the answers name it, for example xnZp.
    private static string CornerName(SectorEdge corner)
        => Camel(corner.ToString());

    // Writes the arrow of geometry.raise that changes a corner of a sector; north is +z.
    private static string ArrowName(SectorEdge corner) => corner switch
    {
        SectorEdge.XnZp => "cornerNW",
        SectorEdge.XpZp => "cornerNE",
        SectorEdge.XpZn => "cornerSE",
        _ => "cornerSW"
    };

    // Lowers the first letter of an enum name, as the JSON of the commands writes it.
    private static string Camel(string name)
        => char.ToLowerInvariant(name[0]) + name[1..];

    // Writes heights as a list in clicks with the unit after the last one, for example "1 click" or "1, 2 and 3 clicks".
    private static string Clicks(IReadOnlyList<int> heights)
    {
        string[] clicks = [.. heights.Select(ClickText.Format)];
        string list = clicks.Length == 1 ? clicks[0] : string.Join(", ", clicks[..^1]) + " and " + clicks[^1];

        return list + (clicks is ["1" or "-1"] ? " click" : " clicks");
    }

    private static string NeighbourSectors(SeamFinding finding)
    {
        string[] sectors = [.. finding.Meeting
            .Select(face => face.Room == finding.Room
                ? $"sector ({face.Sector.X}, {face.Sector.Y})"
                : $"sector ({face.Sector.X}, {face.Sector.Y}) of room {face.Room.Name}")
            .Distinct()];

        if (sectors.Length <= MaxNamedSectors)
            return string.Join(", ", sectors);

        return string.Join(", ", sectors.Take(MaxNamedSectors)) + $" and {sectors.Length - MaxNamedSectors} more";
    }
}
