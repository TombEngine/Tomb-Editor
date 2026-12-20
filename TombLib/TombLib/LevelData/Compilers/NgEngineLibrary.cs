#nullable enable

using System;

namespace TombLib.LevelData.Compilers;

/// <summary>
/// The library of an NG engine (TRNG and TRNG Community Edition) next to <c>tomb4.exe</c>: its file name, which gives the version of the engine
/// that the level compiler writes into the NG header, and whether that version reads the triggers of plugins.
/// </summary>
public static class NgEngineLibrary
{
    /// <summary>The version that the compiler assumes when the library is not next to the game executable.</summary>
    public const string FallbackVersion = "1.3.0.6";

    // TRNG reads the triggers of plugins from this version on.
    private static readonly Version s_firstTrngVersionWithPlugins = new(1, 3, 0, 0);

    /// <summary>
    /// Gets the file name of the library of an NG engine.
    /// </summary>
    /// <param name="version">The game version; an NG engine (<see cref="TRVersion.IsNG"/>).</param>
    /// <returns><c>TRNGCE.dll</c> for TRNG Community Edition, otherwise <c>Tomb_NextGeneration.dll</c>.</returns>
    public static string FileName(TRVersion.Game version)
        => version == TRVersion.Game.TRNGCE ? "TRNGCE.dll" : "Tomb_NextGeneration.dll";

    /// <summary>
    /// Gets the short name of an NG engine for the messages of the compiler.
    /// </summary>
    /// <param name="version">The game version; an NG engine (<see cref="TRVersion.IsNG"/>).</param>
    /// <returns><c>TRNGCE</c> or <c>TRNG</c>.</returns>
    public static string EngineName(TRVersion.Game version)
        => version == TRVersion.Game.TRNGCE ? "TRNGCE" : "TRNG";

    /// <summary>
    /// Tells whether an NG engine reads the triggers of plugins.
    /// </summary>
    /// <param name="version">The game version; an NG engine (<see cref="TRVersion.IsNG"/>).</param>
    /// <param name="engineVersion">The version of the library of the engine.</param>
    /// <returns>
    /// <see langword="true"/> for TRNG Community Edition, which numbers its versions in its own way and always supports plugins, and for TRNG 1.3 and later.
    /// </returns>
    public static bool SupportsPlugins(TRVersion.Game version, Version engineVersion)
        => version == TRVersion.Game.TRNGCE || engineVersion >= s_firstTrngVersionWithPlugins;
}
