#nullable enable

using System.Collections.Generic;
using TombLib.Wad;

namespace TombLib.LevelData.Engines;

/// <summary>What the objects of a wad can have in an engine, and the slots that the engine or the suite knows by their numbers.</summary>
public sealed record WadRules
{
    /// <summary>The animation commands that every engine has.</summary>
    public static IReadOnlyList<WadAnimCommandType> ClassicAnimCommands { get; } =
    [
        WadAnimCommandType.SetPosition,
        WadAnimCommandType.SetJumpDistance,
        WadAnimCommandType.EmptyHands,
        WadAnimCommandType.KillEntity,
        WadAnimCommandType.PlaySound,
        WadAnimCommandType.FlipEffect
    ];

    /// <summary>
    /// Gets a value indicating whether the moveables and the sprite sequences have the slots of Tomb Engine. The catalog of every other engine says which of these slots stands for each of its own.
    /// </summary>
    public required bool HasTombEngineSlots { get; init; }

    /// <summary>Gets the moveable that is the horizon, or <see langword="null"/> for an engine without one.</summary>
    public required uint? HorizonSlot { get; init; }

    /// <summary>Gets the moveables that are waterfalls, whose textures the classic compiler lets scroll.</summary>
    public required IReadOnlyList<uint> WaterfallSlots { get; init; }

    /// <summary>Gets the moveables that are drawn as an overlay of the screen: the binoculars and the target view.</summary>
    public required IReadOnlyList<uint> OpticsSlots { get; init; }

    /// <summary>Gets the moveables that nothing bumps into, whatever box their key frames have. Tomb Engine goes by the box, so a conversion to it empties the box.</summary>
    public required IReadOnlyList<uint> SlotsWithoutCollision { get; init; }

    /// <summary>
    /// Gets the moveables that are 512 units wide and deep to the engine, whatever box their key frames have. Tomb Engine goes by the box, so a conversion to it writes this size into the box.
    /// </summary>
    public required IReadOnlyList<uint> SlotsWithFixedWidth { get; init; }

    /// <summary>Gets a value indicating whether a moveable can have a skinned mesh, one mesh over all its bones.</summary>
    public required bool HasSkinnedMeshes { get; init; }

    /// <summary>
    /// Gets a value indicating whether a mesh is lit as its lighting type says, by its normals or by the shades of its vertices. Without it every mesh has both: it is lit by its normals and shows
    /// the colors of its vertices.
    /// </summary>
    public required bool HasMeshLightingTypes { get; init; }

    /// <summary>Gets a value indicating whether the vertices of a mesh have colors. Without it only the brightness of a vertex color counts.</summary>
    public required bool HasVertexColors { get; init; }

    /// <summary>Gets a value indicating whether the joint of a skin can only connect to the first vertices of the mesh before it (<see cref="SkinJointVertexLimit"/>).</summary>
    public required bool HasSkinJointVertexLimit { get; init; }

    /// <summary>Gets a value indicating whether a static mesh says itself whether it shatters, and with which sound.</summary>
    public required bool HasShatterOnStatics { get; init; }

    /// <summary>Gets a value indicating whether a wad can hold materials and animated sets for the textures of its objects.</summary>
    public required bool HasMaterialsAndAnimatedTextures { get; init; }

    /// <summary>Gets the width and height, in pixels, of the area that a face of a UV-mapped mesh shares its texture in.</summary>
    public required int UvMappedPageSize { get; init; }

    /// <summary>Gets a value indicating whether an animation blends into the next one: by the blend frames and the curve of the animation or of a dispatch, whose next frame is a range then.</summary>
    public required bool HasAnimationBlending { get; init; }

    /// <summary>Gets a value indicating whether an animation can move its object by the movement of its root bone.</summary>
    public required bool HasRootMotion { get; init; }

    /// <summary>Gets a value indicating whether a key frame has a largest size, one byte that counts its words.</summary>
    public required bool HasKeyFrameLimit { get; init; }

    /// <summary>
    /// Gets a value indicating whether the level file holds the vertices of the meshes and the boxes of the key frames at any distance from the origin of their object. Without it they end at
    /// <see cref="Analysis.ObjectReach.Limit"/>, as the boxes of the static meshes do in every engine.
    /// </summary>
    public required bool HasUnlimitedMeshReach { get; init; }

    /// <summary>Gets the commands that an animation can have, in the order of their numbers.</summary>
    public required IReadOnlyList<WadAnimCommandType> AnimCommands { get; init; }

    /// <summary>Gets the places in which the sound of an animation command can play, in the order of their numbers.</summary>
    public required IReadOnlyList<WadSoundEnvironmentType> SoundConditions { get; init; }

    /// <summary>Gets a value indicating whether the flip effect of an animation command can be tied to a foot. Without it the effect always plays.</summary>
    public required bool HasFootConditions { get; init; }

    /// <summary>Gets the states of Lara whose animations move her backwards, which the preview of an animation shows so.</summary>
    public required IReadOnlyList<int> BackwardStates { get; init; }
}
