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

        CompiledLevel.Compile(level, compiler =>
        {
            results.Add(new CompiledRooms(compiler));
            return string.Empty;
        });

        return results.Single();
    }

    /// <summary>Gets a room of a level for one of the classic engines.</summary>
    public tr_room Classic(Room room)
        => ((Dictionary<Room, tr_room>)_rooms)[room];

    /// <summary>Gets a room of a level for TombEngine.</summary>
    public TombEngineRoom TombEngine(Room room)
        => ((Dictionary<Room, TombEngineRoom>)_rooms)[room];
}
