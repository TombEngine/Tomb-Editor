#nullable enable

using System;
using TombLib.LevelData.Analysis.Statistics;

namespace TombEditor.Commands.LevelStyle;

/// <summary>The English words of <c>level.style</c>: what each number means, and how to read them.</summary>
public static class LevelStyleText
{
    // With fewer rooms than this, one more room moves every share by a lot.
    private const int FewRooms = 10;

    /// <summary>Tells what a number means.</summary>
    /// <param name="measure">What is measured.</param>
    /// <returns>The meaning, with its unit.</returns>
    public static string MeaningOf(LevelMeasure measure) => measure switch
    {
        LevelMeasure.UsualRoom => "Floor sectors of the usual room (median).",
        LevelMeasure.LargeRooms => $"Percent of the rooms with more than {LevelProportions.LargeRoom} floor sectors.",
        LevelMeasure.LargestRoom => "Floor sectors of the largest room.",
        LevelMeasure.NarrowPlaces => $"Percent of the floor in places at most {LevelProportions.NarrowWidth} sectors wide, measured across open portals.",
        LevelMeasure.WidePlaces => $"Percent of the floor in places at least {LevelProportions.WideWidth} sectors wide both ways.",
        LevelMeasure.NarrowHeadroom => $"Usual headroom (median) in clicks of places at most {LevelProportions.NarrowWidth} sectors wide.",
        LevelMeasure.OpenHeadroom => $"Usual headroom (median) in clicks of places at least {LevelProportions.OpenWidth} sectors wide, up to the ceiling of the last room above.",
        LevelMeasure.LongestWall => "Sectors of the longest wall that runs straight on.",
        LevelMeasure.FloorSteps => "Percent of neighboring floor sectors that lie at two heights.",
        LevelMeasure.CeilingSteps => "Percent of neighboring floor sectors whose ceilings lie at two heights.",
        LevelMeasure.LevelFloor => "Half of all floor lies in level pieces of at most this many sectors.",
        LevelMeasure.LevelCeiling => "Half of all ceiling lies in level pieces of at most this many sectors.",
        LevelMeasure.Platforms => "Percent of the floor that is a platform with open space below it: a gallery, a bridge, a balcony. Blocks that are solid to the ground are none.",
        LevelMeasure.TexturePieces => "Different pieces of textures on faces.",
        LevelMeasure.TextureBreaks => "Percent of the edges between two textured faces of a room, floor to floor, ceiling to ceiling or wall to wall, where the picture does not run on.",
        LevelMeasure.Lights => "Lights for 100 floor sectors.",
        LevelMeasure.AudioTriggers => "Triggers that play an audio track, in the whole level. Sounds that a volume or a script plays are not counted.",
        LevelMeasure.FixedCameras => "Triggers that show a fixed camera, in the whole level.",
        LevelMeasure.Flybys => "Flyby sequences, in the whole level.",
        LevelMeasure.Enemies => "Enemies, in the whole level.",
        LevelMeasure.Supplies => "Weapons, ammunition, medipacks and other items to pick up, in the whole level, without keys and puzzle items.",
        LevelMeasure.Secrets => "Secrets, in the whole level.",
        _ => throw new ArgumentOutOfRangeException(nameof(measure), measure, "The measure has no words.")
    };

    /// <summary>Tells how to read the numbers of a level.</summary>
    /// <param name="level">The numbers of the level.</param>
    /// <param name="hasSamples">Whether the style has numbers of sample levels.</param>
    /// <returns>The sentences.</returns>
    public static string Reading(LevelNumbers level, bool hasSamples)
    {
        if (level.FloorSectors == 0)
            return "The level has no dry floor yet where Lara can stand, so there is nothing to measure. Build one or two rooms and ask again.";

        string text = hasSamples
            ? "For a level that the user wants in this style. The range is what the sample levels have, not what is right: a number outside it is a hint to look at the named rooms, and a level may differ on purpose."
            : "This design guide has no numbers of sample levels, so only the numbers of this level are answered.";

        if (level.Rooms < FewRooms)
        {
            text += $" The numbers come from few rooms ({level.Rooms}), so one room moves them a lot. The size, the headroom, the steps and the level pieces already tell something, the shares and the numbers "
                + "of the whole level (largestRoom, texturePieces and the counts from audioTriggers on) only when more is built.";
        }

        return text;
    }
}
