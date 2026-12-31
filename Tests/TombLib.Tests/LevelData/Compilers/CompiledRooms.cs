using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.TombEngine;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>The rooms that a level compiler made, as they are before it writes them. Tests that compile must not run in parallel.</summary>
internal sealed class CompiledRooms
{
    private readonly object _rooms;

    private CompiledRooms(LevelCompiler compiler)
    {
        Compiler = compiler;
        _rooms = CompilerStateText.RequiredField(compiler, "_tempRooms");
    }

    /// <summary>Gets the compiler, after the compile.</summary>
    public LevelCompiler Compiler { get; }

    /// <summary>Compiles a level and keeps its rooms.</summary>
    /// <param name="level">The level, with its wads and textures in memory.</param>
    public static CompiledRooms Of(Level level)
    {
        var results = new List<CompiledRooms>(1);
        Compile(level, results.Add);

        return results.Single();
    }

    /// <summary>Compiles a level and keeps its rooms beside the file and the warnings.</summary>
    /// <param name="level">The level, with its wads and textures in memory.</param>
    /// <param name="keep">Gets the rooms.</param>
    public static CompiledLevel Compile(Level level, Action<CompiledRooms> keep) => CompiledLevel.Compile(level, compiler =>
    {
        keep(new CompiledRooms(compiler));
        return string.Empty;
    });

    /// <summary>Gets the rooms that were compiled.</summary>
    public IReadOnlyCollection<Room> Rooms
        => _rooms as Dictionary<Room, tr_room> is { } classic ? classic.Keys : ((Dictionary<Room, TombEngineRoom>)_rooms).Keys;

    /// <summary>Gets a room of a level for one of the classic engines.</summary>
    public tr_room Classic(Room room)
        => ((Dictionary<Room, tr_room>)_rooms)[room];

    /// <summary>Gets a room of a level for TombEngine.</summary>
    public TombEngineRoom TombEngine(Room room)
        => ((Dictionary<Room, TombEngineRoom>)_rooms)[room];
}
