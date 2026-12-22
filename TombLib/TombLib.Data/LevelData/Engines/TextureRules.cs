#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.LevelOptions;

namespace TombLib.LevelData.Engines;

/// <summary>What the textures of a level can have in an engine: footstep sounds and bump maps for each square, and animated sets.</summary>
public sealed record TextureRules
{
    /// <summary>Gets a value indicating whether the squares of a texture have footstep sounds.</summary>
    public required bool HasFootStepSounds { get; init; }

    /// <summary>
    /// Gets the footstep sound with the highest number. An engine without footstep sounds still has one here, so ask <see cref="HasFootStepSounds"/> first.
    /// </summary>
    public required TextureFootStep.Type LastFootStepSound { get; init; }

    /// <summary>Gets a value indicating whether a level has a texture of extra sprites of its own, beside the font and the sky (<see cref="LevelSettings.Tr5ExtraSpritesFilePath"/>).</summary>
    public required bool HasExtraSprites { get; init; }

    /// <summary>Gets a value indicating whether the squares of a texture have bump mapping levels.</summary>
    public required bool HasBumpMaps { get; init; }

    /// <summary>
    /// Gets a value indicating whether the level file holds the textures as 16-bit pages. This is asked of the engine alone: TR1X can dither the textures (<see cref="LevelOption.Dither16BitTextures"/>)
    /// although its level file, which is that of TR1, has no such pages.
    /// </summary>
    public required bool LevelFileHas16BitPages { get; init; }

    /// <summary>Gets the kinds of animated texture sets that the engine plays, in the order the animated texture window offers them.</summary>
    public required IReadOnlyList<AnimatedTextureAnimationType> AnimatedTextureKinds { get; init; }

    /// <summary>Gets the footstep sounds up to <see cref="LastFootStepSound"/>, in the order of their numbers.</summary>
    public IReadOnlyList<TextureFootStep.Type> FootStepSounds
        => [.. Enumerable.Range(0, (int)LastFootStepSound + 1).Select(static value => (TextureFootStep.Type)value)];
}
