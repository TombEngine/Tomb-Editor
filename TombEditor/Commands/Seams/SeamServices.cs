#nullable enable

using Nickelony.Toolkit.Commands;
using System;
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
    /// <summary>The number of findings that a page holds when the arguments name none.</summary>
    public const int DefaultLimit = 50;

    /// <summary>The most findings that a page holds.</summary>
    public const int MaxLimit = 200;

    /// <summary>The most rooms that the counts per room list.</summary>
    public const int MaxListedRooms = 100;

    /// <inheritdoc />
    public SeamListResult List(SeamListArguments arguments)
    {
        Level level = editor.Current.Level;

        if (arguments.Limit is < 1 or > MaxLimit)
            throw new CommandInvalidArgumentsException($"The limit {arguments.Limit} is out of range: a page holds 1 to {MaxLimit} findings.");

        if (arguments.Offset < 0)
            throw new CommandInvalidArgumentsException($"The offset {arguments.Offset} is negative: pass 0 for the first page.");

        IReadOnlyList<SeamFinding> findings = Check(level, arguments);
        var slots = new RoomSlots(level);

        IGrouping<Room, SeamFinding>[] groups = [.. findings.GroupBy(static finding => finding.Room)];
        SeamRoomCount[] rooms = [.. groups.Take(MaxListedRooms).Select(group => new SeamRoomCount(slots[group.Key], group.Key.Name, group.Count()))];

        SeamEntry[] page = [.. findings.Skip(arguments.Offset).Take(arguments.Limit).Select(finding => Entry(finding, slots))];

        SeamListResult result = new(
            findings.Count,
            arguments.Offset,
            Math.Max(0, findings.Count - arguments.Offset - page.Length),
            rooms,
            groups.Length - rooms.Length,
            page,
            string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    private static IReadOnlyList<SeamFinding> Check(Level level, SeamListArguments arguments)
    {
        if (arguments.Room is not int slot)
        {
            if (arguments.Area is not null)
                throw new CommandInvalidArgumentsException("An area is in the coordinates of one room: pass room with it, or leave area out to check the whole level.");

            return SeamCheck.Check(level);
        }

        Room room = RoomLookup.Get(level, slot);
        IReadOnlyList<SeamFinding> findings = SeamCheck.Check(room);

        if (arguments.Area?.ToArea(slot, room) is not RectangleInt2 area)
            return findings;

        return [.. findings.Where(finding => area.Contains(finding.Sector))];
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
