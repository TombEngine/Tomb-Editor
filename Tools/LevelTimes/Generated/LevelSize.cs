namespace LevelTimes.Generated;

/// <summary>The amounts of everything in a generated level.</summary>
/// <param name="Layers">The number of floors of rooms, each of seven by seven rooms.</param>
/// <param name="SectorsPerShape">The number of sectors of a room for each step, slope, wall or low ceiling in it.</param>
/// <param name="FlipRooms">The number of rooms that get a flip room.</param>
/// <param name="Textures">The number of level textures.</param>
/// <param name="AnimatedSets">The number of animated texture sets.</param>
/// <param name="Wads">The number of wads.</param>
/// <param name="Moveables">The number of moveables of all wads.</param>
/// <param name="Statics">The number of statics of all wads.</param>
/// <param name="Objects">The number of moveables and statics placed in the rooms.</param>
/// <param name="Sounds">The number of sounds, with two samples each.</param>
internal sealed record LevelSize(int Layers, int SectorsPerShape, int FlipRooms, int Textures, int AnimatedSets, int Wads, int Moveables, int Statics,
    int Objects, int Sounds)
{
    public static LevelSize Large { get; } = new(Layers: 3, SectorsPerShape: 120, FlipRooms: 8, Textures: 12, AnimatedSets: 25, Wads: 3,
        Moveables: 150, Statics: 250, Objects: 1500, Sounds: 400);

    public static LevelSize Middle { get; } = new(Layers: 1, SectorsPerShape: 36, FlipRooms: 3, Textures: 4, AnimatedSets: 8, Wads: 1,
        Moveables: 50, Statics: 83, Objects: 500, Sounds: 133);
}
