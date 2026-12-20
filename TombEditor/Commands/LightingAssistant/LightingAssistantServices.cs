#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using TombEditor.Commands.Lights;
using TombEditor.Commands.Objects;
using TombEditor.Composition;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Lighting;
using TombLib.LevelData.Lighting;

namespace TombEditor.Commands.LightingAssistant;

/// <summary>
/// The Queries of the lighting assistant (<see cref="ILightingAssistantServices"/>): thin commands over <see cref="RoomLightEstimate"/>, <see cref="RoomLightCheck"/> and
/// <see cref="RoomLightMap"/>, which check the arguments, put the measures in percent and add the commands and addresses that act on them. The service holds no state: it reads the
/// level of the accessor when a query runs.
/// </summary>
/// <param name="editor">Gives the editor whose level the queries read.</param>
public sealed class LightingAssistantServices(EditorAccessor editor) : ILightingAssistantServices
{
    private static readonly LightingLimits s_limits = new(
        Percent(LightingThresholds.TooDark),
        Percent(LightingThresholds.Flat),
        Percent(LightingThresholds.SuggestedDepth));

    private Level Level
        => editor.Current.Level;

    /// <inheritdoc />
    public RoomLightLevelsResult Levels(RoomLightLevelsArguments arguments)
    {
        Level level = Level;
        Room room = RoomLookup.Get(level, arguments.Room);
        RectangleInt2? window = arguments.Area?.ToArea(arguments.Room, room);
        RoomLightEstimate estimate = RoomLightEstimate.Of(room);
        RoomLightReport report = RoomLightCheck.Check(estimate, arguments.MeantToBeDark ?? RoomLightCheck.IsTaggedDark(room));
        RoomLightMapView view = RoomLightMap.Render(estimate, window);

        RoomLightLevelsResult levels = new(
            EntryOf(level, new ObjectAddressBook(level), arguments.Room, report),
            SectorRect.From(view.Area),
            view.Cut,
            RoomLightMap.Reading,
            view.Light,
            view.Depth,
            s_limits,
            string.Empty);

        return levels with { Fingerprint = QueryFingerprint.Of(levels) };
    }

    /// <inheritdoc />
    public LightingCheckResult Check(LightingCheckArguments arguments)
    {
        if (arguments.Offset < 0)
            throw new CommandInvalidArgumentsException($"The offset is {arguments.Offset}; it must be 0 or more.");

        if (arguments.Limit is < 1 or > LightingCheckArguments.MaxLimit)
            throw new CommandInvalidArgumentsException($"The limit is {arguments.Limit}; it must be from 1 to {LightingCheckArguments.MaxLimit}.");

        if (arguments.Rooms is { Count: 0 })
            throw new CommandInvalidArgumentsException("The list of rooms is empty. Name at least one room, or leave rooms out to check every room.");

        Level level = Level;
        int[] slots = arguments.Rooms is null
            ? [.. Enumerable.Range(0, level.Rooms.Length).Where(slot => level.Rooms[slot] is not null)]
            : [.. arguments.Rooms.Distinct().Order()];

        var dark = new HashSet<int>(arguments.DarkRooms ?? []);

        foreach (int slot in dark.Concat(slots))
            RoomLookup.Get(level, slot);

        // Each room is estimated on its own and only read, so the rooms are estimated in parallel.
        RoomLightReport[] reports = [.. slots.AsParallel().AsOrdered().Select(slot =>
        {
            Room room = RoomLookup.Get(level, slot);

            return RoomLightCheck.Check(RoomLightEstimate.Of(room), dark.Contains(slot) || RoomLightCheck.IsTaggedDark(room));
        })];

        (int Slot, RoomLightReport Report)[] answered = [.. slots.Zip(reports).Where(pair => arguments.All || pair.Second.Problems.Count > 0)];
        var book = new ObjectAddressBook(level);
        RoomLightingEntry[] page = [.. answered.Skip(arguments.Offset).Take(arguments.Limit).Select(pair => EntryOf(level, book, pair.Slot, pair.Report))];

        LightingCheckResult result = new(
            reports.Length,
            reports.Count(static report => report.Problems.Contains(LightingProblem.TooDark)),
            reports.Count(static report => report.Problems.Contains(LightingProblem.Flat)),
            reports.Count(static report => report.MeantToBeDark),
            page,
            answered.Length,
            arguments.Offset,
            Math.Max(0, answered.Length - arguments.Offset - page.Length),
            s_limits,
            string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    private static RoomLightingEntry EntryOf(Level level, ObjectAddressBook book, int slot, RoomLightReport report)
    {
        Vector3 color = report.MeanColor;
        SunSuggestionEntry? suggestion = report.Suggestion is { } sun ? SuggestionOf(level, book, slot, report, sun) : null;

        return new RoomLightingEntry(
            slot,
            report.Room.Name,
            report.Problems,
            report.MeantToBeDark,
            report.FloorSectors,
            PercentOf(report.MeanBrightness),
            PercentOf(report.MinBrightness),
            PercentOf(report.MaxBrightness),
            report.DarkSectors,
            new ColorValue(Round(color.X), Round(color.Y), Round(color.Z)),
            (int)MathF.Round(report.Depth * 100.0f),
            report.BakedLights,
            report.DirectionalLights,
            report.Suns,
            Advise(level, slot, report, suggestion),
            suggestion);
    }

    // The settings that bring the sun of a room to the suggestion: lights.set-room-sun takes them for a room with no sun or one, and lights.edit for one of several.
    private static SunSuggestionEntry SuggestionOf(Level level, ObjectAddressBook book, int slot, RoomLightReport report, SunSuggestion sun)
    {
        ObjectTarget? target = null;

        if (report.Suns > 1 && sun.Sun is not null && book.Find(sun.Sun) is { } entry)
            target = new ObjectTarget(entry.Summary.Room, entry.Summary.Index, entry.Fingerprint);

        var settings = new LightSettings(
            Color: new ColorValue(Round(sun.Color.X), Round(sun.Color.Y), Round(sun.Color.Z)),
            Intensity: Round(sun.Intensity),
            DirectionY: MathF.Round(sun.Heading, 1),
            DirectionX: MathF.Round(sun.Tilt, 1),
            Enabled: true,
            ObstructedByGeometry: sun.ObstructedByGeometry,
            Static: true);

        LightEngineSupport support = LightEngineSupport.For(LightType.Sun, level.Settings.GameVersion);

        return new SunSuggestionEntry(
            target is null ? LightsCommandIds.SetRoomSun : LightsCommandIds.Edit,
            target,
            settings,
            (int)MathF.Round(sun.ExpectedDepth * 100.0f),
            new LightGameSupport(support.BakedIntoRooms, support.LightsMoveables, support.Notes));
    }

    private static string Advise(Level level, int slot, RoomLightReport report, SunSuggestionEntry? suggestion)
    {
        var advice = new StringBuilder();

        if (report.Problems.Contains(LightingProblem.TooDark))
        {
            advice.Append($"The floors are too dark: {PercentOf(report.MeanBrightness)}% of normal brightness on average, below {s_limits.TooDark}%. Raise the ambient light ")
                .Append($"({LightsCommandIds.SetRoomAmbient}) or add lights ({LightsCommandIds.Add}), then check again. If the room is meant to be dark, tag it dark, name it in darkRooms of lights.check or pass meantToBeDark to lights.levels. ");
        }

        if (suggestion is not null)
        {
            string cause = (report.BakedLights, report.DirectionalLights) switch
            {
                (0, _) => "It is lit by its ambient light alone",
                (_, 0) => "Its lights reach every face alike, because it has no sun or spot light",
                _ => "Its sun and spot lights are too weak or blocked to shape it"
            };

            advice.Append($"The room is flat: faces that face different ways differ by {(int)MathF.Round(report.Depth * 100.0f)}% of normal brightness, below {s_limits.Flat}%. ")
                .Append(cause).Append($". A subtle sun light gives the geometry depth, like light bouncing off the walls: run {suggestion.Command} ")
                .Append(suggestion.Target is null ? $"with rooms [{slot}]" : "with the target")
                .Append($" and the settings of the suggestion for a depth of about {suggestion.ExpectedDepth}%. ");

            if (suggestion.ExpectedDepth < s_limits.Flat)
                advice.Append("The room geometry blocks the sun even so: move the sun light where it sees the room, or add a spot light. ");

            if (!suggestion.Support.LightsMoveables)
                advice.Append($"In {level.Settings.GameVersion} a sun light is baked into the room but does not light moveables (the compiler drops it from their lights). ");
        }

        return advice.ToString().TrimEnd();
    }

    private static float Percent(float brightness)
        => MathF.Round(brightness * 100.0f, 1);

    private static int? PercentOf(float? brightness)
        => brightness is { } value ? (int)MathF.Round(value * 100.0f) : null;

    private static float Round(float value)
        => MathF.Round(value, 2);
}
