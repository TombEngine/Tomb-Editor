using System.IO;
using System.Reflection;
using System.Runtime.ExceptionServices;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.Utils;

namespace TestSupport;

/// <summary>
/// Runs the floor data of the classic level compiler for one flat sector of a level, with the room table of the level. The compiler has no entry
/// point for it and a full build needs the game directory, so this reaches the private floor data builder by reflection; a rename fails the test
/// with a message that says so.
/// </summary>
internal static class ClassicFloorData
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

    /// <summary>Builds the floor data of a sector and returns the words that the compiler writes for it.</summary>
    /// <param name="level">The level; the compiler looks every room up in the room table that this fills from the existing rooms.</param>
    /// <param name="room">The room of the sector.</param>
    /// <param name="position">The sector position in the room.</param>
    public static List<ushort> Build(Level level, Room room, VectorInt2 position)
    {
        using var compiler = new LevelCompilerClassicTR(level, Path.Combine(Path.GetTempPath(), "classic-floor-data.tr4"), new ProgressReporterSimple());
        var remapping = (Dictionary<Room, int>)(typeof(LevelCompilerClassicTR).GetField("_roomRemapping", Flags)?.GetValue(compiler)
            ?? throw new InvalidOperationException("The room table of the compiler was not found; the test has to follow the change."));

        foreach (var existing in level.ExistingRooms)
            remapping.Add(existing, remapping.Count);

        return Build(compiler, room, position).Words;
    }

    /// <summary>Builds the floor data of a sector with a compiler that has compiled the level, so its tables hold the numbers of the objects.</summary>
    /// <param name="compiler">The compiler, not disposed yet.</param>
    /// <param name="room">The room of the sector.</param>
    /// <param name="position">The sector position in the room.</param>
    /// <returns>The words that the compiler writes for the sector, and the bytes that it writes beside them for the plugins of TRNG.</returns>
    public static (List<ushort> Words, List<byte> PluginBytes) Build(LevelCompilerClassicTR compiler, Room room, VectorInt2 position)
    {
        var build = typeof(LevelCompilerClassicTR).GetMethod("BuildFloorDataForSector", Flags)
            ?? throw new InvalidOperationException("BuildFloorDataForSector was not found; the test has to follow the change.");
        var shapeType = typeof(LevelCompilerClassicTR).Assembly.GetType("TombLib.LevelData.Compilers.Collision.RoomSectorShape")
            ?? throw new InvalidOperationException("RoomSectorShape was not found; the test has to follow the change.");
        var rules = typeof(LevelCompilerClassicTR).Assembly.GetType("TombLib.LevelData.Compilers.Collision.SectorShapeRules")
            ?.GetProperty("Classic", BindingFlags.Static | BindingFlags.Public)?.GetValue(null)
            ?? throw new InvalidOperationException("The classic shape rules were not found; the test has to follow the change.");
        var sector = room.Sectors[position.X, position.Y];
        var floor = Activator.CreateInstance(shapeType, sector, true, Room.RoomConnectionType.NoPortal, false, rules);
        var ceiling = Activator.CreateInstance(shapeType, sector, false, Room.RoomConnectionType.NoPortal, false, rules);
        var words = new List<ushort>();
        var pluginBytes = new List<byte>();

        try
        {
            build.Invoke(compiler, [room, sector, position, floor, ceiling, words, pluginBytes]);
        }
        catch (TargetInvocationException exception) when (exception.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
        }

        return (words, pluginBytes);
    }
}
