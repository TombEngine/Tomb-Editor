#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Texturing;

/// <summary>
/// The kinds of animated texture sets that each engine plays, as the animated texture window offers them.
/// </summary>
public static class AnimatedTextureTypes
{
    /// <summary>
    /// Gets the kinds of animated texture sets that an engine plays.
    /// </summary>
    /// <param name="version">The game version of the level.</param>
    /// <returns>The kinds: frames for every engine, UV rotation for TR4, TRNG, TR5 and Tomb Engine, video for Tomb Engine and the frames of TRNG (pFrames) for the NG engines (TRNG and TRNG Community Edition).</returns>
    public static IReadOnlyList<AnimatedTextureAnimationType> Supported(TRVersion.Game version)
    {
        var types = new List<AnimatedTextureAnimationType> { AnimatedTextureAnimationType.Frames };

        if (version.Native() is TRVersion.Game.TR4 or TRVersion.Game.TR5)
            types.Add(AnimatedTextureAnimationType.UVRotate);

        if (version == TRVersion.Game.TombEngine)
        {
            types.Add(AnimatedTextureAnimationType.Video);
            types.Add(AnimatedTextureAnimationType.UVRotate);
        }

        if (version.IsNG())
            types.Add(AnimatedTextureAnimationType.PFrames);

        return types;
    }
}
