#nullable enable

namespace TombLib.LevelData.Analysis.Statistics;

/// <summary>What <see cref="LevelProportions"/> measures of a level: numbers that tell how large its rooms are, how its floors and ceilings are shaped, and how it is textured and lit.</summary>
/// <remarks>Heights are clicks, areas and lengths sectors, shares percent. Only a dry floor with room to stand counts as floor.</remarks>
public enum LevelMeasure
{
    /// <summary>The floor of the usual room: as many rooms have more as have less.</summary>
    UsualRoom,

    /// <summary>The share of the rooms with more than <see cref="LevelProportions.LargeRoom"/> sectors of floor.</summary>
    LargeRooms,

    /// <summary>The floor of the largest room.</summary>
    LargestRoom,

    /// <summary>The share of the floor in places of at most <see cref="LevelProportions.NarrowWidth"/> sectors in width.</summary>
    NarrowPlaces,

    /// <summary>The share of the floor in places of at least <see cref="LevelProportions.WideWidth"/> sectors in width.</summary>
    WidePlaces,

    /// <summary>The usual headroom of the narrow places.</summary>
    NarrowHeadroom,

    /// <summary>The usual headroom of the places of at least <see cref="LevelProportions.OpenWidth"/> sectors in width.</summary>
    OpenHeadroom,

    /// <summary>The longest wall that runs straight on.</summary>
    LongestWall,

    /// <summary>The share of neighboring sectors whose floors are at two heights.</summary>
    FloorSteps,

    /// <summary>The share of neighboring sectors whose ceilings are at two heights.</summary>
    CeilingSteps,

    /// <summary>Half of the floor lies in level pieces of at most this size.</summary>
    LevelFloor,

    /// <summary>Half of the ceiling lies in level pieces of at most this size.</summary>
    LevelCeiling,

    /// <summary>The share of the floor that is a platform with open space below it, which can be seen from beside.</summary>
    Platforms,

    /// <summary>The different pieces of textures.</summary>
    TexturePieces,

    /// <summary>The share of the edges between two textured faces of a room where the picture does not run on.</summary>
    TextureBreaks,

    /// <summary>The lights for 100 sectors of floor.</summary>
    Lights,

    /// <summary>The triggers that play music or a sound track.</summary>
    AudioTriggers,

    /// <summary>The triggers that show a fixed camera.</summary>
    FixedCameras,

    /// <summary>The flyby sequences.</summary>
    Flybys,

    /// <summary>The enemies.</summary>
    Enemies,

    /// <summary>The weapons, the ammunition, the medipacks and the other items to pick up, without keys and puzzle items.</summary>
    Supplies,

    /// <summary>The secrets.</summary>
    Secrets
}
