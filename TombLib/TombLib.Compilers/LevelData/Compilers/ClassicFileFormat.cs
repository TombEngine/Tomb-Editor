#nullable enable

using System;

namespace TombLib.LevelData.Compilers;

/// <summary>
/// The level file of a classic engine where it differs from the files of the others: how a value is written, not what the engine can do, which is in <see cref="Engines.EngineSpec"/>. The parts that
/// only one file has are in the writer of that file.
/// </summary>
internal sealed record ClassicFileFormat
{
    /// <summary>Gets a value indicating whether the file is that of TRNG: the file of TR4 with a header of TRNG behind it, and with the values that TRNG added in its triggers.</summary>
    public required bool IsTrng { get; init; }

    /// <summary>Gets a value indicating whether the light of a whole room is one gray value, rather than a color of 24 bits.</summary>
    public required bool HasGrayRoomLight { get; init; }

    /// <summary>Gets the room flag that stands for quicksand. TR3 has it where the later files have the flag that turns the lens flare off.</summary>
    public required short QuicksandRoomFlag { get; init; }

    /// <summary>Gets a value indicating whether the attributes of a room vertex are the strength of the light effect, with 16 for none, rather than flags that make the vertex move and glow.</summary>
    public required bool HasLightStrengthInRoomVertices { get; init; }

    /// <summary>Gets a value indicating whether a room vertex has a flag that keeps it from moving. The flag is broken in the later engines.</summary>
    public required bool HasNoMovementFlagInRoomVertices { get; init; }

    /// <summary>Gets a value indicating whether a room vertex has a color of 32 bits and a normal, rather than two words for its light.</summary>
    public required bool HasColorInRoomVertices { get; init; }

    /// <summary>Gets a value indicating whether the word that names the box of a sector also holds the footstep sound of the sector, in its low four bits.</summary>
    public required bool SharesBoxWithFootStepSound { get; init; }

    /// <summary>Gets a value indicating whether an overlap of two boxes has flags for a jump and for a monkey swing.</summary>
    public required bool HasOverlapFlags { get; init; }

    /// <summary>
    /// Gets what the second light of a static mesh holds, from the static mesh and its first light. TR2 reads it as a light, TRNG as the OCB, and TR5 does not draw a static mesh without a 1 here. The
    /// other files do not have it, or nothing reads it.
    /// </summary>
    public required Func<StaticInstance, ushort, ushort> SecondStaticMeshLight { get; init; }

    /// <summary>Gets the file that an engine reads.</summary>
    /// <param name="version">The engine.</param>
    /// <returns>The file; that of TR4 for Tomb Engine, which has a compiler of its own and asks only where the room statistics measure its rooms as those of a classic level.</returns>
    public static ClassicFileFormat Of(TRVersion.Game version) => version switch
    {
        TRVersion.Game.TR1 or TRVersion.Game.TR1X => s_tr1,
        TRVersion.Game.TR2 or TRVersion.Game.TR2X => s_tr2,
        TRVersion.Game.TR3 or TRVersion.Game.TR3X => s_tr3,
        TRVersion.Game.TRNG or TRVersion.Game.TRNGCE => s_trng,
        TRVersion.Game.TR5 => s_tr5,
        _ => s_tr4
    };

    private static readonly ClassicFileFormat s_tr1 = new()
    {
        IsTrng = false,
        HasGrayRoomLight = true,
        QuicksandRoomFlag = 0x0080,
        HasLightStrengthInRoomVertices = false,
        HasNoMovementFlagInRoomVertices = false,
        HasColorInRoomVertices = false,
        SharesBoxWithFootStepSound = false,
        HasOverlapFlags = false,
        SecondStaticMeshLight = static (_, _) => 0
    };

    private static readonly ClassicFileFormat s_tr2 = new()
    {
        IsTrng = false,
        HasGrayRoomLight = true,
        QuicksandRoomFlag = 0x0080,
        HasLightStrengthInRoomVertices = true,
        HasNoMovementFlagInRoomVertices = true,
        HasColorInRoomVertices = false,
        SharesBoxWithFootStepSound = false,
        HasOverlapFlags = false,
        SecondStaticMeshLight = static (_, light) => light
    };

    private static readonly ClassicFileFormat s_tr3 = new()
    {
        IsTrng = false,
        HasGrayRoomLight = true,
        QuicksandRoomFlag = 0x0080,
        HasLightStrengthInRoomVertices = false,
        HasNoMovementFlagInRoomVertices = true,
        HasColorInRoomVertices = false,
        SharesBoxWithFootStepSound = true,
        HasOverlapFlags = false,
        SecondStaticMeshLight = static (_, _) => 0
    };

    private static readonly ClassicFileFormat s_tr4 = new()
    {
        IsTrng = false,
        HasGrayRoomLight = false,
        QuicksandRoomFlag = 0x0004,
        HasLightStrengthInRoomVertices = false,
        HasNoMovementFlagInRoomVertices = false,
        HasColorInRoomVertices = false,
        SharesBoxWithFootStepSound = true,
        HasOverlapFlags = true,
        SecondStaticMeshLight = static (_, _) => 0
    };

    private static readonly ClassicFileFormat s_trng = s_tr4 with
    {
        IsTrng = true,
        SecondStaticMeshLight = static (instance, _) => (ushort)instance.Ocb
    };

    private static readonly ClassicFileFormat s_tr5 = new()
    {
        IsTrng = false,
        HasGrayRoomLight = false,
        QuicksandRoomFlag = 0x0004,
        HasLightStrengthInRoomVertices = false,
        HasNoMovementFlagInRoomVertices = false,
        HasColorInRoomVertices = true,
        SharesBoxWithFootStepSound = true,
        HasOverlapFlags = true,
        SecondStaticMeshLight = static (_, _) => 1
    };
}
