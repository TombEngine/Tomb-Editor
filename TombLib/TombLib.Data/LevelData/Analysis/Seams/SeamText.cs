#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombLib.LevelData.Analysis.Seams;

/// <summary>Writes the message and the suggested fix of a <see cref="SeamFinding"/>, with heights in clicks of 256 units relative to the room of the finding.</summary>
internal static class SeamText
{
    // The most neighbouring sectors that a fix names; the rest are counted.
    private const int MaxNamedSectors = 4;

    private static readonly FindingFormat s_found = new("Seams.Found", "The {0} of sector ({1}, {2}) is one piece from {3} to {4} clicks, but at its {5} another face ends at {6}. The light can jump there, and a thin crack can show.");
    private static readonly FindingFormat s_foundAcrossPortal = new("Seams.FoundAcrossPortal", "The {0} of sector ({1}, {2}) is one piece from {3} to {4} clicks, but at its {5} a face of the room behind the portal ends at {6}. The light can jump there, and a thin crack can show.") { Kind = "Seams.Found" };
    private static readonly FindingFormat s_moveStep = new("Seams.MoveStep", "Move the diagonal step of sector ({0}, {1}) at its {2} to {3}, or bring the corners of {4} there to {5} or {6} clicks.");
    private static readonly FindingFormat s_addFloorSplit = new("Seams.AddFloorSubdivision", "Add a floor subdivision to sector ({0}, {1}) with its {2} at {3}, or bring the corners of {4} there to {5} or {6} clicks.");
    private static readonly FindingFormat s_addCeilingSplit = new("Seams.AddCeilingSubdivision", "Add a ceiling subdivision to sector ({0}, {1}) with its {2} at {3}, or bring the corners of {4} there to {5} or {6} clicks.");
    private static readonly FindingFormat s_moveSurface = new("Seams.MoveSurface", "Move the floor or the ceiling of sector ({0}, {1}) at its {2} to {3}, or bring the corners of {4} there to {5} or {6} clicks.");
    private static readonly FindingFormat s_oneClick = new("Seams.OneClick", "1 click");
    private static readonly FindingFormat s_clicks = new("Seams.Clicks", "{0} clicks");
    private static readonly FindingFormat s_sector = new("Seams.Sector", "sector ({0}, {1})");
    private static readonly FindingFormat s_sectorOfRoom = new("Seams.SectorOfRoom", "sector ({0}, {1}) of the room '{2}'");

    /// <summary>Writes what is wrong.</summary>
    /// <param name="finding">The finding.</param>
    /// <returns>The message.</returns>
    public static FindingText Message(SeamFinding finding)
    {
        return (finding.IsAcrossPortal ? s_foundAcrossPortal : s_found).With(PlaceTexts.Face(finding.Face), finding.Sector.X, finding.Sector.Y,
            ClickText.Format(finding.Bottom), ClickText.Format(finding.Top), PlaceTexts.Corner(finding.Corner), Heights(finding));
    }

    /// <summary>Writes how to fix it.</summary>
    /// <param name="finding">The finding.</param>
    /// <returns>The suggested fix.</returns>
    public static FindingText Fix(SeamFinding finding)
    {
        FindingFormat format = finding.Face switch
        {
            _ when finding.Face.IsReverseDiagonal() => s_moveStep,
            _ when finding.Face.IsFloorWall() => s_addFloorSplit,
            _ when finding.Face.IsCeilingWall() => s_addCeilingSplit,
            _ => s_moveSurface
        };

        return format.With(finding.Sector.X, finding.Sector.Y, PlaceTexts.Corner(finding.Corner), Heights(finding), NeighbourSectors(finding), ClickText.Format(finding.Bottom), ClickText.Format(finding.Top));
    }

    private static FindingText Heights(SeamFinding finding)
    {
        if (finding.Heights is [Level.FullClickHeight])
            return s_oneClick;

        return s_clicks.With(FindingText.List(finding.Heights.Select(ClickText.Format)));
    }

    private static FindingText NeighbourSectors(SeamFinding finding)
    {
        return FindingText.List(
            finding.Meeting
                .Select(static face => (face.Room, face.Sector))
                .Distinct()
                .Select(face => face.Room == finding.Room ? s_sector.With(face.Sector.X, face.Sector.Y) : s_sectorOfRoom.With(face.Sector.X, face.Sector.Y, face.Room.Name)),
            MaxNamedSectors);
    }
}
