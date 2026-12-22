#nullable enable

using System;

namespace TombLib.LevelData.Compilers;

/// <summary>
/// The TRNG version that the level compiler writes into the NG header of a level, and what that version tells about plugins.
/// The engine reads the header as a TRNG version, also when the level is built for TRNG Community Edition.
/// </summary>
public static class NgHeaderVersion
{
    /// <summary>The library of TRNG next to <c>tomb4.exe</c>, whose product version the header of a TRNG level has.</summary>
    public const string TrngLibraryFileName = "Tomb_NextGeneration.dll";

    /// <summary>The version that the header of a TRNG level has when <see cref="TrngLibraryFileName"/> is not next to the game executable.</summary>
    public const string TrngFallback = "1.3.0.6";

    /// <summary>
    /// The version that the header of a TRNG Community Edition level always has. The community edition numbers its own versions in
    /// another way, so the version of its library does not go into the header.
    /// </summary>
    public const string CommunityEdition = "1.3.0.7";

    // TRNG reads the triggers of plugins from this version on.
    private static readonly Version s_firstVersionWithPlugins = new(1, 3, 0, 0);

    /// <summary>
    /// Gets the header version of an NG engine that does not depend on the game folder.
    /// </summary>
    /// <param name="version">The game version; an NG engine (<see cref="TRVersion.IsNG"/>).</param>
    /// <returns>
    /// <see cref="CommunityEdition"/> for TRNG Community Edition; <see langword="null"/> for TRNG, whose header version is read from
    /// <see cref="TrngLibraryFileName"/>.
    /// </returns>
    public static string? Fixed(TRVersion.Game version)
        => version == TRVersion.Game.TRNGCE ? CommunityEdition : null;

    /// <summary>
    /// Tells whether the engine of a level with this header version reads the triggers of plugins.
    /// </summary>
    /// <param name="headerVersion">The version in the NG header.</param>
    /// <returns><see langword="true"/> from TRNG 1.3 on, which <see cref="CommunityEdition"/> is.</returns>
    public static bool SupportsPlugins(Version headerVersion)
        => headerVersion >= s_firstVersionWithPlugins;
}
