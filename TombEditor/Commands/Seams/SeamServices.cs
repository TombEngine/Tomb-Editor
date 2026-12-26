#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands.Spatial;
using TombEditor.Composition;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Seams;

namespace TombEditor.Commands.Seams;

/// <summary>
/// The Query of the Seams group (<see cref="ISeamServices"/>): a thin page over <see cref="SeamCheck"/>, which checks the arguments, filters by room and area and adds the slots of
/// the rooms. The service holds no state: it reads the level of the editor when the query runs.
/// </summary>
/// <param name="editor">Gives the editor whose level the query reads.</param>
public sealed class SeamServices(EditorAccessor editor) : ISeamServices
{
    /// <summary>The most rooms that the counts per room list.</summary>
    public const int MaxListedRooms = 100;

    /// <inheritdoc />
    public SeamListResult List(SeamListArguments arguments)
    {
        Level level = editor.Current.Level;

        // The page is checked before the level is, so a refused call does not pay for the check.
        AnswerPage.Check(arguments.Offset, arguments.Limit);

        IReadOnlyList<SeamFinding> findings = Check(level, arguments);
        var slots = new RoomSlots(level);

        IGrouping<Room, SeamFinding>[] groups = [.. findings.GroupBy(static finding => finding.Room)];
        SeamRoomCount[] rooms = [.. groups.Take(MaxListedRooms).Select(group => new SeamRoomCount(slots[group.Key], group.Key.Name, group.Count()))];

        (IReadOnlyList<SeamFinding> taken, int remaining) = AnswerPage.Take(findings, arguments.Offset, arguments.Limit);
        SeamEntry[] page = [.. taken.Select(finding => Entry(finding, slots))];

        SeamListResult result = new(
            findings.Count,
            arguments.Offset,
            remaining,
            rooms,
            groups.Length - rooms.Length,
            page,
            string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    private static IReadOnlyList<SeamFinding> Check(Level level, SeamListArguments arguments)
    {
        IReadOnlyList<(int Slot, Room Room)>? rooms = RoomLookup.GetAsked(level, arguments.Room, arguments.Rooms);

        if (arguments.Area is null)
            return rooms is null ? SeamCheck.Check(level) : [.. rooms.SelectMany(static room => SeamCheck.Check(room.Room))];

        if (rooms is not [(int slot, Room only)])
            throw new CommandInvalidArgumentsException("An area is in the coordinates of one room: pass room with it, or leave area out.");

        RectangleInt2 area = arguments.Area.ToArea(slot, only);

        return [.. SeamCheck.Check(only).Where(finding => area.Contains(finding.Sector))];
    }

    private static SeamEntry Entry(SeamFinding finding, RoomSlots slots)
    {
        return new SeamEntry(
            slots[finding.Room],
            finding.Sector.X,
            finding.Sector.Y,
            finding.Face,
            finding.Corner,
            finding.Bottom,
            finding.Top,
            finding.Heights,
            finding.IsAcrossPortal,
            [.. finding.Meeting.Select(face => new SeamMeetingFace(slots[face.Room], face.Sector.X, face.Sector.Y, face.Face))],
            finding.Message,
            finding.SuggestedFix);
    }
}
