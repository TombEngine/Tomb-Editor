namespace LevelTimes;

/// <summary>The messages of the loader and the compilers that start a step, with the names of the steps.</summary>
internal static class StepNames
{
    /// <summary>The message of the loader that only comes when it has read the rooms before the files, so it can differ between two runs.</summary>
    public const string Waiting = "Waiting for wads, textures and imported geometry";

    /// <summary>The steps of opening a level.</summary>
    public static IReadOnlyDictionary<string, string> Opening { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Reading sound catalogs..."] = "Sound catalogs",
        ["Reading wads..."] = "Wads",
        ["Reading textures..."] = "Textures",
        ["Reading imported geometry..."] = "Imported geometry",
        ["Loading sound catalogs into level"] = "Sound catalogs",
        ["Loading wads into level"] = "Wads",
        ["Loading textures into level"] = "Textures",
        ["Loading imported geometry into level"] = "Imported geometry",
        ["Loading rooms"] = "Rooms",
        ["Linking rooms with objects"] = "Links of objects",
        ["Building world geometry"] = "Room geometry and light",
        [Waiting] = "Rest of the files"
    };

    /// <summary>The steps of building a level, of all engines.</summary>
    public static IReadOnlyDictionary<string, string> Building { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Tomb Raider Level Compiler"] = "Order of rooms",
        ["Tomb Engine Level Compiler"] = "Order of rooms",
        ["Building materials"] = "Materials",
        ["Preparing WAD data"] = "Wads",
        ["Lighting Rooms"] = "Light of rooms",
        ["Building rooms"] = "Rooms",
        ["Matching vertex colors on portals..."] = "Colors at portals",
        ["Vertex colors on portals matched."] = "Rooms",
        ["Packing textures"] = "Texture packing",
        ["Building pathfinding data"] = "Pathfinding",
        ["Building sound sources"] = "Objects",
        ["Building items table"] = "Objects",
        ["Building cameras and sinks"] = "Objects",
        ["Building floordata"] = "Floor data",
        ["Building sprites"] = "Sprites",
        ["Building final texture map"] = "Texture pages",
        ["Writing level file..."] = "Tables of the file",
        ["Writing texture data..."] = "Texture pages",
        ["Preparing sounds"] = "Sounds",
        ["Compressing media data"] = "Compression and writing",
        ["Writing final level"] = "Compression and writing"
    };
}
