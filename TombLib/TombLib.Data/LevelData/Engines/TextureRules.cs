#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Utils;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Engines;

/// <summary>What the textures of a level can have in an engine: footstep sounds and bump maps for each square, and animated sets.</summary>
public sealed record TextureRules
{
    /// <summary>The most pixels that the texture of one face can span in the classic engines: a texture page.</summary>
    public const float ClassicFaceSpan = 256.0f;

    /// <summary>The blend modes without the extra ones, for an engine that has more than the normal one.</summary>
    public static IReadOnlyList<BlendMode> ClassicBlendModes { get; } = [BlendMode.Normal, BlendMode.Additive];

    /// <summary>Gets a value indicating whether the squares of a texture have footstep sounds.</summary>
    public required bool HasFootStepSounds { get; init; }

    /// <summary>
    /// Gets the footstep sound with the highest number. An engine without footstep sounds still has one here, so ask <see cref="HasFootStepSounds"/> first.
    /// </summary>
    public required TextureFootStep.Type LastFootStepSound { get; init; }

    /// <summary>Gets a value indicating whether a level has a font texture of its own (<see cref="LevelSettings.FontTextureFilePath"/>).</summary>
    public required bool HasFontTexture { get; init; }

    /// <summary>Gets a value indicating whether a level has a sky texture of its own (<see cref="LevelSettings.SkyTextureFilePath"/>).</summary>
    public required bool HasSkyTexture { get; init; }

    /// <summary>Gets a value indicating whether a level has a texture of extra sprites of its own, beside the font and the sky (<see cref="LevelSettings.Tr5ExtraSpritesFilePath"/>).</summary>
    public required bool HasExtraSprites { get; init; }

    /// <summary>Gets the limit that says how large a texture page is, or <see langword="null"/> for the pages of 256 by 256 pixels of the classic games.</summary>
    public required Limit? PageLimit { get; init; }

    /// <summary>Gets the most pixels that the texture of one face can span in each direction. A face with more is drawn with a warning, and the compiler leaves it out.</summary>
    public required float MaxFaceSpan { get; init; }

    /// <summary>Gets a value indicating whether the squares of a texture have bump mapping levels.</summary>
    public required bool HasBumpMaps { get; init; }

    /// <summary>
    /// Gets a value indicating whether the compiler gives the textures of a level their bump mapping levels. TR5 gets the levels that a texture has from another engine, although
    /// <see cref="HasBumpMaps"/> says that a texture has none there, so nobody can set them.
    /// </summary>
    public required bool GetsBumpMaps { get; init; }

    /// <summary>Gets a value indicating whether a face can be drawn from both sides. Without it the compiler writes a double-sided face twice, once for each side.</summary>
    public required bool HasDoubleSidedFaces { get; init; }

    /// <summary>
    /// Gets a value indicating whether a double-sided face is two faces in the level file, one for each side. That is so where a face has one side only (<see cref="HasDoubleSidedFaces"/>), and in
    /// Tomb Engine, whose compiler writes the second side itself.
    /// </summary>
    public required bool HasFaceForEachSide { get; init; }

    /// <summary>Gets a value indicating whether a texture has a material: textures for its normals, its shine and the like beside the color.</summary>
    public required bool HasMaterials { get; init; }

    /// <summary>
    /// Gets a value indicating whether a texture can be half transparent: pixels with an alpha between 0 and 255 make it <see cref="BlendMode.AlphaBlend"/>. Without it every pixel that is not
    /// opaque makes it <see cref="BlendMode.AlphaTest"/>.
    /// </summary>
    public required bool HasAlphaBlending { get; init; }

    /// <summary>
    /// Gets the blend modes that a level offers for a texture, in the order the texture panel shows them. The extra blending modes of the level settings can add some.
    /// </summary>
    public required Func<LevelSettings, IReadOnlyList<BlendMode>> BlendModes { get; init; }

    /// <summary>
    /// Gets the blend modes that a wad offers for a face, in the order the mesh editor shows them. A wad has no level settings, so it offers the extra ones too, and additive blending for every
    /// engine; the compiler of a level leaves out what its engine does not have (<see cref="HighestCompiledBlendMode"/>).
    /// </summary>
    public required IReadOnlyList<BlendMode> WadBlendModes { get; init; }

    /// <summary>
    /// Gets the blend mode with the highest number that the classic compiler writes for the engine, which a texture with a higher one gets instead, or <see langword="null"/> when it writes them all.
    /// </summary>
    public required BlendMode? HighestCompiledBlendMode { get; init; }

    /// <summary>Gets the kinds of animated texture sets that the engine plays, in the order the animated texture window offers them.</summary>
    public required IReadOnlyList<AnimatedTextureAnimationType> AnimatedTextureKinds { get; init; }

    /// <summary>
    /// Gets a value indicating whether the speed of an <see cref="AnimatedTextureAnimationType.UVRotate"/> set is one of a list, in which 0 takes the speed from the script. The frames per second of a
    /// set that turns are one of a list too.
    /// </summary>
    public required bool HasScriptedUvRotate { get; init; }

    /// <summary>
    /// Gets a value indicating whether an <see cref="AnimatedTextureAnimationType.UVRotate"/> set has a speed and a direction of its own instead of frames per second.
    /// </summary>
    public required bool HasUvRotateDirection { get; init; }

    /// <summary>Gets the most frames of an animated set that the animated texture window takes without a warning, or <see langword="null"/> when it never warns.</summary>
    public required int? MaxAnimatedFrames { get; init; }

    /// <summary>
    /// Gets a sentence about what gives the game more places for texture infos than <see cref="TombLib.Wad.Catalog.Limit.TexInfos"/> says, for the warning of the compiler. It is
    /// <see langword="null"/> where nothing does.
    /// </summary>
    public required string? MoreTextureInfosNote { get; init; }

    /// <summary>Tells whether the engine plays a kind of animated texture sets.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns><see langword="true"/> for the kinds of <see cref="AnimatedTextureKinds"/>.</returns>
    public bool Plays(AnimatedTextureAnimationType kind)
        => AnimatedTextureKinds.Contains(kind);

    /// <summary>Gets the footstep sounds up to <see cref="LastFootStepSound"/>, in the order of their numbers.</summary>
    public IReadOnlyList<TextureFootStep.Type> FootStepSounds
        => [.. Enumerable.Range(0, (int)LastFootStepSound + 1).Select(static value => (TextureFootStep.Type)value)];
}
