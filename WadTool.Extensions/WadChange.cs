using System.Collections.Generic;
using System.Numerics;
using TombLib.Extensions;

namespace WadTool.Extensions;

/// <summary>
/// One change of a wad. A later version can add some.
/// </summary>
public abstract record WadChange
{
    private protected WadChange()
    { }
}

/// <summary>
/// Deletes an object.
/// </summary>
/// <param name="Slot">The slot of the object.</param>
public sealed record DeleteObject(WadSlot Slot) : WadChange;

/// <summary>
/// Makes the object that a new slot of the main window starts with: a moveable with one bone, a static without corners, or a sprite sequence without sprites. <see cref="SetStatic"/>, <see cref="SetMoveable"/>
/// and <see cref="SetSprites"/> make one with content.
/// </summary>
/// <param name="Slot">The slot, which is empty after the edit.</param>
public sealed record CreateObject(WadSlot Slot) : WadChange;

/// <summary>
/// Moves an object to another slot.
/// </summary>
/// <param name="From">The slot of the object.</param>
/// <param name="To">The new slot, which is of the same kind. No other object may be in it after the edit.</param>
public sealed record MoveObject(WadSlot From, WadSlot To) : WadChange;

/// <summary>
/// Copies objects into the wad, as the copy of the main window does it: a moveable that comes from a wad for another engine is converted.
/// </summary>
/// <param name="From">The wad to copy from, which can be the destination wad itself.</param>
/// <param name="Copies">The objects. One change for all of them is much faster than one for each when they have to be converted.</param>
public sealed record CopyObjects(WadPlace From, IReadOnlyList<WadCopy> Copies) : WadChange
{
    /// <summary>Gets whether a copy replaces the object that is in its slot. Without it, the edit is refused when a slot is occupied.</summary>
    public bool Replace { get; init; }

    /// <summary>Gets whether the Lara of an older engine is replaced by the Lara that comes with WadTool when she is copied into a wad for TombEngine. Without it, she is converted.</summary>
    public bool UseShippedLara { get; init; }
}

/// <summary>
/// An object to copy.
/// </summary>
/// <param name="From">The slot of the object.</param>
/// <param name="To">
/// The slot for the copy, or <see langword="null"/> for the slot that belongs to the object in the engine of the destination. The edit is refused when that engine has none or several for it.
/// </param>
public readonly record struct WadCopy(WadSlot From, WadSlot? To = null);

/// <summary>
/// Sets how the meshes of an object are lit. A sprite sequence has none, so nothing happens to it.
/// </summary>
/// <param name="Slot">The slot of the object.</param>
/// <param name="Lighting">The lighting.</param>
public sealed record SetLighting(WadSlot Slot, WadLighting Lighting) : WadChange;

/// <summary>
/// Gives a moveable or a static values for its Lua properties, as the window for them does. The objects of a level that have no value of their own follow them.
/// </summary>
/// <param name="Slot">The slot of the object.</param>
/// <param name="Values">
/// The values by <see cref="LuaPropertyInfo.Name"/>, as Lua writes them, or <see langword="null"/> for the default. A property that is not named stays as it is. The edit is refused for a property that the object
/// does not have, and for a value that is not exactly one of its type and its range. A calculation is none.
/// </param>
/// <example>
/// Makes an enemy tougher in all levels that use the wad:
/// <code>
/// new SetLuaProperties(slot, new Dictionary&lt;string, string?&gt; { ["hitPoints"] = "120", ["bloodColor"] = "TEN.Color(255,0,0)" })
/// </code>
/// </example>
public sealed record SetLuaProperties(WadSlot Slot, IReadOnlyDictionary<string, string?> Values) : WadChange;

/// <summary>
/// Resizes a moveable with all of its key frames, or a static, as the window for it does. WadTool remembers the original size, so a later resize can start from there without a loss.
/// </summary>
/// <param name="Slot">The slot of the object.</param>
/// <param name="Factors">The factors along the three axes, each above 0. The object may not leave the range of the files of the games.</param>
/// <remarks><see cref="WadEditOutcome.Warnings"/> has what the window would tell, such as a skin that is a moveable of its own.</remarks>
/// <example>
/// Gives an object its original size back:
/// <code>
/// new ResizeObject(slot, Vector3.One) { FromOriginal = true, ResizesMovement = true }
/// </code>
/// </example>
public sealed record ResizeObject(WadSlot Slot, Vector3 Factors) : WadChange
{
    /// <summary>
    /// Gets whether the factors count from the original size (<see cref="WadObject.Scale"/>) and not from the present one. The window always does so. The movement then is the original one too, unless
    /// <see cref="ResizesMovement"/> is set.
    /// </summary>
    public bool FromOriginal { get; init; }

    /// <summary>Gets whether the speeds, the jumps and the moves of the animations get the factors too.</summary>
    public bool ResizesMovement { get; init; }
}

/// <summary>
/// Sets how much of their pictures the meshes of an object bring into a level, as the commands of the main window for it do. A sprite sequence has none, so nothing happens to it.
/// </summary>
/// <param name="Slot">The slot of the object.</param>
/// <param name="Mapping">The mapping.</param>
public sealed record SetTextureMapping(WadSlot Slot, TextureMapping Mapping) : WadChange;

/// <summary>
/// How much of a picture the faces of a mesh bring into a level.
/// </summary>
public enum TextureMapping
{
    /// <summary>Each face brings only what it shows. This fits tiles of a picture that has more than the mesh needs.</summary>
    Tiles,

    /// <summary>The faces share whole pages of the picture, so nothing shows at the seams of a mesh that is unwrapped on one picture.</summary>
    Pages
}

/// <summary>
/// Packs what the meshes of some objects show of their pictures into few shared ones, as Consolidate textures does. Nothing happens to objects with a texture that is too large for that.
/// </summary>
/// <param name="Slots">The slots of the objects, which share the new pictures. Sprite sequences have none to pack.</param>
/// <remarks>A trial of it (<see cref="IWadEdits.CheckAsync"/>) takes as long as the edit.</remarks>
public sealed record PackTextures(IReadOnlyList<WadSlot> Slots) : WadChange;

/// <summary>
/// Gives a static other values, or makes a new one in an empty slot. What is not set stays as it is. <see cref="StaticValues"/> says what the values mean, and <see cref="IOpenWads.ReadStaticAsync"/> reads
/// them.
/// </summary>
/// <param name="Slot">The slot of the static.</param>
/// <example>
/// Makes a static twice as large and lets its boxes follow:
/// <code>
/// new SetStatic(slot) { Placement = new MeshPlacement { Scale = new Vector3(2) }, FitBoxes = true }
/// </code>
/// </example>
public sealed record SetStatic(WadSlot Slot) : WadChange
{
    /// <summary>Gets the new mesh, which <see cref="IWadModels"/> has read or made for a wad of the same engine. It can go into several slots. A new static needs one.</summary>
    public IWadMesh? Mesh { get; init; }

    /// <summary>Gets whether the box to collide with and the box to see the static by stay as they are when it gets a mesh. Without it, both get the size of the mesh. A new static has none to keep.</summary>
    public bool KeepBoxes { get; init; }

    /// <summary>Gets whether both boxes get the size of the mesh when it stays or is only placed otherwise, as Calculate does in the static editor.</summary>
    public bool FitBoxes { get; init; }

    /// <summary>Gets a scale, a turn and a move that go into the mesh, or <see langword="null"/> for none. The lights stay where they are, and the boxes do so without <see cref="FitBoxes"/>.</summary>
    public MeshPlacement? Placement { get; init; }

    /// <summary>Gets the box to collide with. The heights can be in either order; WadTool stores them as the games need them.</summary>
    public WadBox? CollisionBox { get; init; }

    /// <summary>Gets the box to see the static by.</summary>
    public WadBox? VisibilityBox { get; init; }

    /// <summary>Gets whether the static breaks when it is hit. Only a wad for TombEngine can have one that does.</summary>
    public bool? Shatters { get; init; }

    /// <summary>Gets the number of the sound of that, or -1 for the one of the game.</summary>
    public int? ShatterSound { get; init; }

    /// <summary>Gets the flags.</summary>
    public int? Flags { get; init; }

    /// <summary>Gets the light that reaches all sides, from 0 to 255.</summary>
    public int? AmbientLight { get; init; }

    /// <summary>Gets the lights of the static editor. They color the corners of a mesh that is lit by its colors, and so does <see cref="AmbientLight"/>, unless <see cref="KeepColors"/> is set.</summary>
    public IReadOnlyList<StaticLight>? Lights { get; init; }

    /// <summary>
    /// Gets whether the corners of the mesh keep their colors while <see cref="AmbientLight"/> or <see cref="Lights"/> change. The static then only remembers the new values. The mesh is
    /// lit with them when a light is changed the next time, in the static editor or by an edit without this.
    /// </summary>
    /// <example>
    /// The ambient light of a static whose shades were painted by hand:
    /// <code>
    /// await edits.ApplyAsync(new WadEdit("Set the ambient light", [new SetStatic(slot) { AmbientLight = 80, KeepColors = true }]));
    /// </code>
    /// </example>
    public bool KeepColors { get; init; }
}

/// <summary>
/// Gives a sprite sequence other sprites, or makes a new one in an empty slot.
/// </summary>
/// <param name="Slot">The slot of the sprite sequence.</param>
/// <param name="Sprites">All sprites in their order. To change one of them, read them with <see cref="IOpenWads.ReadSpritesAsync"/> and give the list back with another picture in its place.</param>
public sealed record SetSprites(WadSlot Slot, IReadOnlyList<SpriteImage> Sprites) : WadChange;

/// <summary>
/// Gives a moveable another skeleton, other meshes or another skin, or makes a new one in an empty slot. What is not set stays as it is.
/// </summary>
/// <param name="Slot">The slot of the moveable.</param>
/// <example>
/// Replaces the mesh of the second bone:
/// <code>
/// IReadOnlyList&lt;SkeletonBone&gt;? bones = await wads.ReadSkeletonAsync(WadPlace.Destination, slot);
///
/// await edits.ApplyAsync(new WadEdit("Replace the head", [new SetMoveable(slot)
/// {
///     Bones = [.. bones!.Select((bone, i) =&gt; i == 1 ? bone with { Mesh = mesh } : bone)]
/// }]));
/// </code>
/// </example>
public sealed record SetMoveable(WadSlot Slot) : WadChange
{
    /// <summary>
    /// Gets all bones after the edit in their order, or <see langword="null"/> to leave them. A bone that is not in the list any more is deleted, with its turns in all key frames, and the corners of a skin that
    /// it moved go to its parent. <see cref="WadEditOutcome.Warnings"/> tells when the links do not make one tree. A new moveable needs at least one bone.
    /// </summary>
    public IReadOnlyList<SkeletonBone>? Bones { get; init; }

    /// <summary>Gets the new mesh that covers all bones, which only the wads of TombEngine have. The weights of its corners say which bones move them, by their places after the edit. Its weights can name only bones that the moveable has after the edit.</summary>
    public IWadMesh? Skin { get; init; }

    /// <summary>Gets whether that mesh is taken away.</summary>
    public bool RemoveSkin { get; init; }
}

/// <summary>
/// Changes, adds and deletes animations of a moveable, also of one that the same edit makes. The key frames need a turn for each bone that the moveable has after the edit.
/// </summary>
/// <param name="Slot">The slot of the moveable.</param>
/// <example>
/// Makes all animations end with their last key frame:
/// <code>
/// IReadOnlyList&lt;MoveableAnimation&gt;? animations = await wads.ReadAnimationsAsync(WadPlace.Destination, slot);
///
/// await edits.ApplyAsync(new WadEdit("Correct the ends", [new SetAnimations(slot)
/// {
///     Changed = animations!.Select((animation, i) =&gt; (Number: i, Animation: animation with { EndFrame = null })).ToDictionary(item =&gt; item.Number, item =&gt; item.Animation)
/// }]));
/// </code>
/// </example>
public sealed record SetAnimations(WadSlot Slot) : WadChange
{
    /// <summary>Gets the animations that take the place of others, by the numbers of those.</summary>
    public IReadOnlyDictionary<int, MoveableAnimation> Changed { get; init; } = new Dictionary<int, MoveableAnimation>();

    /// <summary>Gets the animations that come to the end of the list. The first one gets the number that the list had animations before the edit, unless some are deleted.</summary>
    public IReadOnlyList<MoveableAnimation> Added { get; init; } = [];

    /// <summary>
    /// Gets the numbers of the animations to delete. Everything in this change names the animations by the numbers before that. The later ones move up, and the links to them follow, as when the user deletes
    /// some; a link to one that is gone keeps its number.
    /// </summary>
    public IReadOnlyList<int> Deleted { get; init; } = [];
}

/// <summary>
/// Works on the animations of a moveable with the tools of the animation editor. An edit cannot set animations of the same moveable too (<see cref="SetAnimations"/>).
/// </summary>
/// <param name="Slot">The slot of the moveable.</param>
/// <param name="Work">What to do, one after the other. Each finds the animations as the ones before it left them.</param>
/// <example>
/// Mirrors an animation and lets its boxes follow:
/// <code>
/// new EditAnimations(slot, [new MirrorFrames(3), new FitCollisionBoxes(3)])
/// </code>
/// </example>
public sealed record EditAnimations(WadSlot Slot, IReadOnlyList<AnimationWork> Work) : WadChange
{
    /// <summary>
    /// Gets whether everything that names a game frame goes where its pose goes when <see cref="InsertFrames"/>, <see cref="DeleteFrames"/>, <see cref="InterpolateFrames"/>, <see cref="SlowDownAnimation"/> or
    /// <see cref="ReverseFrames"/> move the poses: the commands, the frames of the state changes, and the links of all animations of the moveable to the animation. Without it only the commands move,
    /// as in the editor, and only when an animation is slowed down or turned around. The other work moves everything already, or moves no pose.
    /// </summary>
    /// <remarks>
    /// The frames of a state change whose poses were all deleted become the one frame that took their place, and a warning says so. When frames are turned around, only the frames of a state change that are
    /// turned as a whole move, and no link does: an animation that starts another one starts it at the same time as before.
    /// </remarks>
    /// <example>
    /// Cuts the still key frames at the start of a recording, with the sounds, the state changes and the links following:
    /// <code>
    /// new EditAnimations(slot, [new DeleteFrames(3, new KeyFrameRange(0, 11))]) { MovesFrameLinks = true }
    /// </code>
    /// </example>
    public bool MovesFrameLinks { get; init; }
}

/// <summary>
/// Changes the animated textures of the wad. The list replaces the present one, so give the ones that stay too, as <see cref="IOpenWads.ReadAnimatedTexturesAsync"/> reads them. Those are not checked again. An edit
/// can do it once.
/// </summary>
/// <param name="Textures">All animated textures that the wad has afterwards.</param>
/// <example>
/// Makes all of them twice as fast:
/// <code>
/// if (await wads.ReadAnimatedTexturesAsync(WadPlace.Destination) is { } textures)
///     await edits.ApplyAsync(new WadEdit("Speed up", [new SetAnimatedTextures([.. textures.Select(texture =&gt; texture with { FramesPerSecond = Math.Min(texture.FramesPerSecond * 2, 120) })])]));
/// </code>
/// </example>
public sealed record SetAnimatedTextures(IReadOnlyList<WadAnimatedTexture> Textures) : WadChange;

/// <summary>
/// Changes the file that a picture of the wad comes from, for all faces and all frames that show it. No file is written: <see cref="IWadModels.ExportPictureAsync"/> does that. An edit can do it once for each picture.
/// </summary>
/// <param name="Picture">The picture, as <see cref="IOpenWads.ReadPicturesAsync"/> reads it before the edit. So pictures can get the files of each other in one edit.</param>
/// <param name="File">
/// The full path of the file, or <see langword="null"/> to keep the picture only in the wad. The wad shows what the file has, and loads it each time that it is opened. So the file must be there, and it cannot be smaller than what
/// the faces show.
/// </param>
/// <example>
/// Finds the pictures again after their folder was moved:
/// <code>
/// IReadOnlyList&lt;WadPicture&gt; pictures = await wads.ReadPicturesAsync(WadPlace.Destination) ?? [];
/// IEnumerable&lt;WadPicture&gt; missing = pictures.Where(item =&gt; item.File is not null &amp;&amp; !File.Exists(item.File));
///
/// await edits.ApplyAsync(new WadEdit("Find the pictures", [.. missing.Select(item =&gt; new SetPictureFile(item.Picture, Path.Combine(newFolder, Path.GetFileName(item.File!))))]));
/// </code>
/// </example>
public sealed record SetPictureFile(ExtensionPicture Picture, string? File) : WadChange;

/// <summary>
/// Changes what the extension keeps in the file of the wad, which <see cref="IOwnWadData"/> reads. An edit can do it once.
/// </summary>
/// <param name="Data">The data, which replaces what was there, or <see langword="null"/> to keep nothing any more.</param>
public sealed record SetOwnData(ExtensionData? Data) : WadChange;
