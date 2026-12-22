#nullable enable

namespace TombLib.LevelData.Compilers;

/// <summary>
/// The level file of a classic engine where it differs from the files of the others: how a value is written, not what the engine can do, which is in <see cref="Engines.EngineSpec"/>. The parts that
/// only one file has are in the writer of that file.
/// </summary>
internal sealed record ClassicFileFormat
{
    /// <summary>Gets a value indicating whether the file is that of TRNG: the file of TR4 with a header of TRNG behind it, and with the values that TRNG added in its triggers.</summary>
    public required bool IsTrng { get; init; }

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
        IsTrng = false
    };

    private static readonly ClassicFileFormat s_tr2 = new()
    {
        IsTrng = false
    };

    private static readonly ClassicFileFormat s_tr3 = new()
    {
        IsTrng = false
    };

    private static readonly ClassicFileFormat s_tr4 = new()
    {
        IsTrng = false
    };

    private static readonly ClassicFileFormat s_trng = s_tr4 with
    {
        IsTrng = true
    };

    private static readonly ClassicFileFormat s_tr5 = new()
    {
        IsTrng = false
    };
}
