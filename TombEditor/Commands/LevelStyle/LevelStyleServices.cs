#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands.LevelGuide;
using TombEditor.Composition;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Statistics;

namespace TombEditor.Commands.LevelStyle;

/// <summary>
/// The core of <c>level.style</c> (<see cref="ILevelStyleServices"/>): it shows what <see cref="LevelProportions"/> measures beside the numbers of the style
/// (<see cref="DesignGuides.FindNumbers"/>). The service holds no state: it reads the level of the editor when the query runs.
/// </summary>
/// <param name="editor">Gives the editor whose level the query reads.</param>
public sealed class LevelStyleServices(EditorAccessor editor) : ILevelStyleServices
{
    private const int MaxRooms = 5;

    /// <inheritdoc />
    public LevelStyleResult Measure(LevelStyleArguments arguments)
    {
        if (DesignGuides.Find(arguments.Style) is null)
            throw new CommandInvalidArgumentsException(DesignGuides.DescribeMissing(arguments.Style));

        return Compare(editor.Current.Level, arguments.Style, DesignGuides.FindNumbers(arguments.Style));
    }

    /// <summary>Measures a level and holds it against the numbers of a style.</summary>
    /// <param name="level">The level.</param>
    /// <param name="style">The id of the style.</param>
    /// <param name="samples">The numbers of the style, or <see langword="null"/> when it has none.</param>
    /// <returns>The answer.</returns>
    public static LevelStyleResult Compare(Level level, string style, StyleNumbers? samples)
    {
        LevelNumbers numbers = LevelProportions.Measure(level);

        var result = new LevelStyleResult(
            style,
            LevelStyleText.Reading(numbers, samples is not null),
            samples?.Levels,
            numbers.Rooms,
            numbers.FlipRooms,
            numbers.FloorSectors,
            [.. numbers.Numbers.Select(number => Describe(level, number, samples?.Ranges.GetValueOrDefault(number.Measure)))],
            string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    private static LevelStyleNumber Describe(Level level, LevelNumber number, MeasureRange? range)
    {
        RoomNumber[] outside = range is null ? [] : [.. number.RoomsOutside(range)];

        return new LevelStyleNumber(
            number.Measure,
            LevelStyleText.MeaningOf(number.Measure),
            number.Value,
            range?.Lowest,
            range?.Middle,
            range?.Highest,
            range?.PlaceOf(number.Value) ?? RangePlace.Unknown,
            [.. outside.Take(MaxRooms).Select(room => new LevelStyleRoom(Array.IndexOf(level.Rooms, room.Room), room.Room.Name, room.Value))],
            Math.Max(outside.Length - MaxRooms, 0));
    }
}
