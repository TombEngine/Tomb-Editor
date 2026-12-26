#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The address of an object: either the room slot, the index in the object list of the room and the fingerprint of that list (all three, from <c>objects.list</c>), or the script id, or the Lua name.
/// A script id or a Lua name names the object for good, so it needs no fingerprint; an index can name another object after an add or a delete, so the fingerprint guards it.
/// </summary>
/// <param name="Room">The slot of the room in the room list of the level.</param>
/// <param name="Index">The index of the object in the object list of the room.</param>
/// <param name="Fingerprint">The fingerprint of the object list of the room, as <c>objects.list</c> gave it; a command refuses when the list changed since.</param>
/// <param name="ScriptId">The script id of the object, instead of the room, the index and the fingerprint.</param>
/// <param name="LuaName">The Lua name of the object, instead of the room, the index and the fingerprint.</param>
public sealed record ObjectTarget(
    [property: Description("The slot of the room. Give it with index and fingerprint.")] int? Room = null,
    [property: Description("The index of the object in the object list of the room. Give it with room and fingerprint.")] int? Index = null,
    [property: Description("The fingerprint that objects.list returned for the room. The command refuses when the object list changed since.")] string? Fingerprint = null,
    [property: Description("The script id of the object. Needs no room, index or fingerprint.")] uint? ScriptId = null,
    [property: Description("The Lua name of the object. Needs no room, index or fingerprint.")] string? LuaName = null);

/// <summary>The axes around which an object turns.</summary>
public enum ObjectRotationAxis
{
    /// <summary>The vertical axis (turns the object left or right).</summary>
    Y,

    /// <summary>The horizontal axis (tilts the object up or down).</summary>
    X,

    /// <summary>The axis along the view direction (rolls the object).</summary>
    Roll
}

/// <summary>The kinds of object that <c>objects.add</c> places.</summary>
public enum AddableObjectKind
{
    /// <summary>A camera.</summary>
    Camera,

    /// <summary>A flyby camera.</summary>
    FlybyCamera,

    /// <summary>A room sprite (only in the early games).</summary>
    Sprite,

    /// <summary>A sink.</summary>
    Sink,

    /// <summary>A memo.</summary>
    Memo,

    /// <summary>A ghost block.</summary>
    GhostBlock,

    /// <summary>A sound source.</summary>
    SoundSource,

    /// <summary>A box volume (Tomb Engine only).</summary>
    BoxVolume,

    /// <summary>A sphere volume (Tomb Engine only).</summary>
    SphereVolume,

    /// <summary>A moveable of the wads of the level.</summary>
    Moveable,

    /// <summary>A static mesh of the wads of the level.</summary>
    Static
}

/// <summary>The arguments of <c>objects.list</c>.</summary>
/// <param name="Room">The slot of the room, or <see langword="null"/> for the whole level.</param>
/// <param name="LuaName">A text that the Lua name of the listed objects contains, or <see langword="null"/> for every object.</param>
/// <param name="Offset">How many objects of the whole level to skip.</param>
/// <param name="Limit">The most objects of the whole level to answer.</param>
public sealed record ListObjectsArguments(
    [property: Description("The slot of the room in the room list of the level. Without it the objects of every room, page by page.")] int? Room = null,
    [property: Description("Only objects whose Lua name contains this text, ignoring case.")] string? LuaName = null,
    [property: Description("For the whole level: how many matching objects to skip, from 0. For the next page, pass the offset of the previous answer plus the number of its objects.")] int Offset = 0,
    [property: Description("For the whole level: the most objects to answer, from 1 to 200; 50 by default. The list of one room has no pages.")] int Limit = AnswerPage.DefaultLimit);

/// <summary>The arguments of <c>objects.get</c>.</summary>
/// <param name="Target">The object.</param>
public sealed record GetObjectArguments(
    [property: Description("The object: its room, index and fingerprint from objects.list or another list, or its script id, or its Lua name.")] ObjectTarget Target);

/// <summary>The arguments of <c>objects.rotate</c>.</summary>
/// <param name="Target">The object.</param>
/// <param name="Axis">The axis.</param>
/// <param name="Degrees">The angle to add, in degrees.</param>
public sealed record RotateObjectArguments(
    ObjectTarget Target,
    [property: Description("The axis: y, x or roll.")] ObjectRotationAxis Axis,
    [property: Description("The angle to add to the current rotation, in degrees.")] float Degrees);

/// <summary>The arguments of <c>objects.move</c>.</summary>
/// <param name="Target">The object.</param>
/// <param name="X">The distance along x, in world units (1024 units are a sector).</param>
/// <param name="Y">The distance upwards, in world units.</param>
/// <param name="Z">The distance along z, in world units.</param>
public sealed record MoveObjectArguments(
    ObjectTarget Target,
    [property: Description("How far to move along x, in world units (a sector is 1024): a distance, not the new x. For a new x, pass it minus the present one, which objects.get tells.")] float X = 0.0f,
    [property: Description("How far to move up, in world units; negative moves down.")] float Y = 0.0f,
    [property: Description("How far to move along z, in world units: a distance, not the new z.")] float Z = 0.0f);

/// <summary>The arguments of <c>objects.move-to-room</c>.</summary>
/// <param name="Target">The object.</param>
/// <param name="Room">The slot of the room that receives the object.</param>
public sealed record MoveObjectToRoomArguments(
    ObjectTarget Target,
    [property: Description("The slot of the room that receives the object.")] int Room);

/// <summary>The arguments of <c>objects.rename</c>.</summary>
/// <param name="Target">The object.</param>
/// <param name="Name">The new Lua name; empty clears it.</param>
public sealed record RenameObjectArguments(
    ObjectTarget Target,
    [property: Description("The new Lua name. An empty name clears it. The name must be free in the level.")] string Name);

/// <summary>The arguments of <c>objects.add</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The sector column.</param>
/// <param name="Z">The sector row.</param>
/// <param name="Kind">The kind of object.</param>
/// <param name="ItemId">The id of the moveable or static mesh, for those kinds.</param>
/// <param name="After">For a flyby camera: the flyby camera that the new one follows in its sequence.</param>
public sealed record AddObjectArguments(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sector column in the room, from 0.")] int X,
    [property: Description("The sector row in the room, from 0.")] int Z,
    [property: Description("The kind of object.")] AddableObjectKind Kind,
    [property: Description("The id of the moveable or static mesh in the wads of the level. Needed for the kinds moveable and static.")] int? ItemId = null,
    [property: Description("For a flyby camera: the flyby camera that the new one follows in its sequence.")] ObjectTarget? After = null);

/// <summary>The arguments of <c>objects.add-ghost-blocks</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Area">The sectors that get a ghost block, in the coordinates of the room.</param>
public sealed record AddGhostBlocksArguments(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sectors that get a ghost block, in the coordinates of the room.")] SectorRect Area);

/// <summary>The arguments of <c>objects.move-lara</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The sector column.</param>
/// <param name="Z">The sector row.</param>
public sealed record MoveLaraArguments(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sector column in the room, from 0.")] int X,
    [property: Description("The sector row in the room, from 0.")] int Z);

/// <summary>The arguments of <c>objects.assign-script-id</c>.</summary>
/// <param name="Target">The object.</param>
public sealed record AssignScriptIdArguments(ObjectTarget Target);

/// <summary>The arguments of <c>objects.split-sector-object</c>.</summary>
/// <param name="Target">The sector based object.</param>
/// <param name="Area">The sectors that the part gets, in the coordinates of the room of the object.</param>
public sealed record SplitSectorObjectArguments(
    ObjectTarget Target,
    [property: Description("The sectors that the part gets, in the coordinates of the room of the object.")] SectorRect Area);

/// <summary>The arguments of <c>objects.delete</c>.</summary>
/// <param name="Target">The object.</param>
public sealed record DeleteObjectArguments(ObjectTarget Target);

/// <summary>A color of three components from 0 to 1 (a component may exceed 1 for a light).</summary>
/// <param name="R">The red component.</param>
/// <param name="G">The green component.</param>
/// <param name="B">The blue component.</param>
public sealed record ColorValue(
    [property: Description("The red component, from 0; 1 is the full color, and a light or a tint can go up to 2.")] float R,
    [property: Description("The green component, from 0; 1 is the full color.")] float G,
    [property: Description("The blue component, from 0; 1 is the full color.")] float B);

/// <summary>The arguments of <c>objects.color-static-meshes</c>.</summary>
/// <param name="Rooms">The slots of the rooms.</param>
/// <param name="Color">The color, or nothing for the ambient light of each room.</param>
public sealed record ColorStaticMeshesArguments(
    [property: Description("The slots of the rooms whose static meshes get the color.")] IReadOnlyList<int> Rooms,
    [property: Description("The color. Without it, each room gives its static meshes its own ambient light color.")] ColorValue? Color = null);

/// <summary>The arguments of <c>objects.edit</c>: the object, and the values to give it. Every value is optional, and a value that is left out stays as it is.</summary>
/// <param name="Target">The object.</param>
/// <param name="Ocb">The OCB of a moveable or a static mesh.</param>
/// <param name="CodeBits">The activation code bits of a moveable.</param>
/// <param name="Invisible">Whether a moveable starts invisible.</param>
/// <param name="ClearBody">Whether the body of a moveable is cleared when it dies (no reflection in Tomb Engine).</param>
/// <param name="Color">The tint of a moveable, a static mesh or a room sprite.</param>
/// <param name="Scale">The scale of a static mesh (Tomb Engine).</param>
/// <param name="SoundId">The sound of a sound source, by its id.</param>
/// <param name="SoundName">The sound of a sound source, by its name.</param>
/// <param name="PlayMode">When a sound source plays.</param>
/// <param name="SpriteSequence">The sprite sequence of a room sprite.</param>
/// <param name="SpriteFrame">The frame of a room sprite.</param>
/// <param name="Text">The text of a memo.</param>
/// <param name="AlwaysDisplay">Whether the editor always shows the text of a memo.</param>
/// <param name="Opacity">The faces of a portal.</param>
/// <param name="Mirror">Whether a portal is a classic mirror (Tomb Engine).</param>
/// <param name="ReflectLara">Whether the mirror of a portal reflects Lara (Tomb Engine).</param>
/// <param name="ReflectMoveables">Whether the mirror of a portal reflects the moveables (Tomb Engine).</param>
/// <param name="ReflectStatics">Whether the mirror of a portal reflects the static meshes (Tomb Engine).</param>
/// <param name="ReflectSprites">Whether the mirror of a portal reflects the sprites (Tomb Engine).</param>
/// <param name="ReflectLights">Whether the mirror of a portal reflects the lights (Tomb Engine).</param>
/// <param name="NgFlags">The flags of a static mesh in TRNG, by name.</param>
/// <param name="FloorCorners">The offsets of the floor corners of a ghost block.</param>
/// <param name="CeilingCorners">The offsets of the ceiling corners of a ghost block.</param>
/// <param name="FloorSplit">The diagonal of the floor of a ghost block, or none.</param>
/// <param name="CeilingSplit">The diagonal of the ceiling of a ghost block, or none.</param>
/// <param name="FloorStepHalf">The offsets of the step half of the floor of a ghost block at the two ends of the diagonal.</param>
/// <param name="CeilingStepHalf">The offsets of the step half of the ceiling of a ghost block at the two ends of the diagonal.</param>
/// <param name="WallHalf">Whether the main half of the diagonal of a ghost block is a wall.</param>
/// <param name="VisualOffset">Whether a height that is not whole clicks is wanted for its looks in an engine that collides at whole clicks.</param>
/// <param name="AllowTriangles">Whether a ghost block may make a floor or a ceiling of the collision that is not square in a level that is without them.</param>
public sealed record EditObjectArguments(
    [property: Description("The object: its room, index and fingerprint from objects.list, or its script id, or its Lua name.")] ObjectTarget Target,
    [property: Description("Moveable (TR4 and later) or static mesh (TRNG only, where it holds the flags of the static mesh): the OCB, from -32768 to 32767. Its meaning depends on the object.")] int? Ocb = null,
    [property: Description("Moveable: the five activation code bits as a number from 0 to 31 (bit 0 is the first switch; 31 means active from the start).")] int? CodeBits = null,
    [property: Description("Moveable: whether it starts invisible.")] bool? Invisible = null,
    [property: Description("Moveable: whether its body is cleared when it dies; in Tomb Engine this flag means no reflection.")] bool? ClearBody = null,
    [property: Description("Moveable, static mesh or room sprite: the tint, each component from 0 to 2 where 1 is the color of the model or the picture. Refused for a model that the game cannot tint (its meshes are lit by normals in the classic engines); Tomb Engine tints every moveable and static mesh. The level keeps the tint of a sprite in every version with room sprites, but only TR3 draws it: TR1, TR2, TR1X and TR2X take one brightness from it, and TR3X draws the sprite without it.")] ColorValue? Color = null,
    [property: Description("Static mesh in Tomb Engine: the scale, greater than 0, where 1 is the size of the model. Other versions have no scale of their own (TRNG keeps it in the OCB flags).")] float? Scale = null,
    [property: Description("Sound source: the id of the sound, as the sound catalogs of the level number it. Give soundId or soundName, not both.")] int? SoundId = null,
    [property: Description("Sound source: the name of the sound in the sound catalogs of the level, case ignored, instead of its id.")] string? SoundName = null,
    [property: Description("Sound source: when it plays: always, onlyInBaseRoom (flip maps off), onlyInAlternateRoom (flip maps on) or automatic.")] SoundSourcePlayMode? PlayMode = null,
    [property: Description("Room sprite (TR1 to TR3 and their TRX versions): the sprite sequence, as the wads of the level number it. A new sequence starts at frame 0 unless spriteFrame is given.")] int? SpriteSequence = null,
    [property: Description("Room sprite: the frame in its sequence, from 0.")] int? SpriteFrame = null,
    [property: Description("Memo: the text.")] string? Text = null,
    [property: Description("Memo: whether the editor always shows the text, not only when the memo is selected.")] bool? AlwaysDisplay = null,
    [property: Description("Portal: its faces: none (an open portal), solidFaces (drawn and not passable, Toggle opacity 1) or traversableFaces (drawn and passable, for water surfaces and the like, Toggle opacity 2). Like the Toggle opacity commands it changes this side of the portal only; the portal of the other room keeps its faces, so set it too when both sides should match.")] PortalOpacity? Opacity = null,
    [property: Description("Portal in Tomb Engine: whether it is a classic mirror, as Toggle classic portal mirror sets it.")] bool? Mirror = null,
    [property: Description("Portal in Tomb Engine: whether its mirror reflects Lara. The reflections count only while the portal is a mirror; each is on by default.")] bool? ReflectLara = null,
    [property: Description("Portal in Tomb Engine: whether its mirror reflects the moveables, as Reflect moveables of the portal window sets it.")] bool? ReflectMoveables = null,
    [property: Description("Portal in Tomb Engine: whether its mirror reflects the static meshes.")] bool? ReflectStatics = null,
    [property: Description("Portal in Tomb Engine: whether its mirror reflects the sprites.")] bool? ReflectSprites = null,
    [property: Description("Portal in Tomb Engine: whether its mirror reflects the lights.")] bool? ReflectLights = null,
    [property: Description("Static mesh in TRNG (and TRNG Community Edition): its flags by name, which the OCB holds, as the check boxes of the static mesh window set them; a flag that is left out stays. Give ngFlags or ocb, not both.")] NgStaticFlagsEdit? NgFlags = null,
    [property: Description("Ghost block: the offsets of its floor corners from the floor of its sector, in world units (256 units are a click, positive is up); a corner that is left out stays.")] GhostCornersEdit? FloorCorners = null,
    [property: Description("Ghost block: the offsets of its ceiling corners from the ceiling of its sector, in world units (positive is up); a corner that is left out stays.")] GhostCornersEdit? CeilingCorners = null,
    [property: Description("Ghost block: gives the collision of the floor a diagonal step that is not drawn, named by the corner of its main half (xnZp, xpZp, xpZn or xnZn), or none to remove it. Three of the floorCorners then move the main half, and the corner opposite moves the step half, which is flat at it unless floorStepHalf is given. A surface has one diagonal in the collision, so it replaces a drawn fold or step along the other line.")] DiagonalSplit? FloorSplit = null,
    [property: Description("Ghost block: the same for the ceiling.")] DiagonalSplit? CeilingSplit = null,
    [property: Description("Ghost block with a floorSplit: the offsets of the step half of the floor at its diagonal corner of the lower x and of the higher x, in world units, to tilt it.")] StepHalfHeights? FloorStepHalf = null,
    [property: Description("Ghost block with a ceilingSplit: the same for the ceiling.")] StepHalfHeights? CeilingStepHalf = null,
    [property: Description("Ghost block: whether the main half of its diagonal is a wall that only the collision has. The floor and the ceiling have the same split then, so one of floorSplit and ceilingSplit is enough; the offsets move the other half. Not solid in TR1 and TR2.")] bool? WallHalf = null,
    [property: Description(WholeClicks.OffsetDescription)] bool VisualOffset = false,
    [property: Description(TriangleGuard.AllowDescription)] bool AllowTriangles = false);

/// <summary>The offsets of the corners of a surface of a ghost block that <c>objects.edit</c> sets; a corner that is left out stays.</summary>
/// <param name="XnZn">The corner of the lower X and the lower Z.</param>
/// <param name="XpZn">The corner of the higher X and the lower Z.</param>
/// <param name="XpZp">The corner of the higher X and the higher Z.</param>
/// <param name="XnZp">The corner of the lower X and the higher Z.</param>
public sealed record GhostCornersEdit(
    [property: Description("The offset of the corner of the lower X and the lower Z (south-west on the 2D map), in world units; 256 units are a click.")] int? XnZn = null,
    [property: Description("The offset of the corner of the higher X and the lower Z (south-east), in world units.")] int? XpZn = null,
    [property: Description("The offset of the corner of the higher X and the higher Z (north-east), in world units.")] int? XpZp = null,
    [property: Description("The offset of the corner of the lower X and the higher Z (north-west), in world units.")] int? XnZp = null);

/// <summary>
/// The flags of a static mesh in TRNG that <c>objects.edit</c> sets, by the names of the check boxes of the static mesh window. A flag that is left out stays. The scale shares its bits with the
/// first ten flags, so they are set only while the mesh is not scalable.
/// </summary>
/// <param name="DisableCollision">Lara and the creatures pass through the mesh.</param>
/// <param name="GlassTransparency">The mesh is drawn as glass.</param>
/// <param name="IceTransparency">The mesh is drawn as ice.</param>
/// <param name="DamageLara">The mesh hurts Lara when she touches it.</param>
/// <param name="BurnLara">The mesh sets Lara on fire when she touches it.</param>
/// <param name="ExplodeKilling">The mesh explodes and kills Lara when she touches it.</param>
/// <param name="PoisonLara">The mesh poisons Lara when she touches it.</param>
/// <param name="HugeCollision">The mesh collides with its whole box.</param>
/// <param name="HardShatter">The mesh shatters only to strong weapons.</param>
/// <param name="HeavyTrigger">The mesh activates a heavy trigger when something collides with it.</param>
/// <param name="SpecificShatter">The mesh is shattered by specific moveables.</param>
/// <param name="Scalable">Whether the OCB holds a scale instead of the first ten flags.</param>
/// <param name="Scale">The scale, in hundredths of the size of the model.</param>
public sealed record NgStaticFlagsEdit(
    [property: Description("Disable collision: Lara and the creatures pass through the mesh.")] bool? DisableCollision = null,
    [property: Description("Glass transparency: the mesh is drawn see-through, as glass.")] bool? GlassTransparency = null,
    [property: Description("Ice transparency: the mesh is drawn see-through, as ice.")] bool? IceTransparency = null,
    [property: Description("Damage Lara on collision.")] bool? DamageLara = null,
    [property: Description("Burn Lara on collision: she catches fire.")] bool? BurnLara = null,
    [property: Description("Explode killing on collision: the mesh explodes and kills Lara.")] bool? ExplodeKilling = null,
    [property: Description("Poison Lara on collision.")] bool? PoisonLara = null,
    [property: Description("Huge collision: the mesh collides with its whole box.")] bool? HugeCollision = null,
    [property: Description("Hard shatter: the mesh shatters only to strong weapons.")] bool? HardShatter = null,
    [property: Description("Activate heavy trigger on collision.")] bool? HeavyTrigger = null,
    [property: Description("Shatterable by specific moveables. Counts whether the mesh is scalable or not.")] bool? SpecificShatter = null,
    [property: Description("Whether the mesh is scalable: the OCB then holds the scale in the bits of the first ten flags, which cannot be set while it is. Turning it on needs scale.")] bool? Scalable = null,
    [property: Description("The scale of a scalable mesh in hundredths of the size of the model, from 0 to 1023 (100 is the size of the model); giving it makes the mesh scalable.")] int? Scale = null);

/// <summary>Where <c>objects.duplicate</c> puts one copy.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The sector column.</param>
/// <param name="Z">The sector row.</param>
/// <param name="Height">The height above the floor.</param>
public sealed record DuplicatePlacement(
    [property: Description("The slot of the room that receives the copy.")] int Room,
    [property: Description("The sector column in the room, from 0.")] int X,
    [property: Description("The sector row in the room, from 0.")] int Z,
    [property: Description("The height of the copy above the middle of the floor of the sector, in world units (256 units are a click); 0 puts it on the floor, as Stamp does.")] float Height = 0.0f);

/// <summary>The arguments of <c>objects.duplicate</c>.</summary>
/// <param name="Target">The object to copy.</param>
/// <param name="Placements">Where the copies go.</param>
public sealed record DuplicateObjectArguments(
    [property: Description("The object to copy: its room, index and fingerprint from objects.list, or its script id, or its Lua name. It must be an object with a position (not a portal, a trigger or a ghost block).")] ObjectTarget Target,
    [property: Description("Where the copies go, one copy for each placement, at most 64.")] IReadOnlyList<DuplicatePlacement> Placements)
{
    /// <summary>The most placements of one call.</summary>
    public const int MaxPlacements = 64;
}

/// <summary>The kinds of object that <c>objects.replace</c> replaces.</summary>
public enum ReplaceableItemKind
{
    /// <summary>Moveables.</summary>
    Moveable,

    /// <summary>Static meshes.</summary>
    Static
}

/// <summary>The arguments of <c>objects.replace</c>.</summary>
/// <param name="Kind">Whether moveables or static meshes are replaced.</param>
/// <param name="From">The id of the item that is replaced.</param>
/// <param name="To">The id of the item that takes its place.</param>
/// <param name="Rooms">The rooms to replace in, or all rooms.</param>
/// <param name="Ocb">The OCB that an object must have to be replaced, or any.</param>
public sealed record ReplaceObjectsArguments(
    [property: Description("Whether moveables or static meshes are replaced.")] ReplaceableItemKind Kind,
    [property: Description("The id of the moveable or static mesh that is replaced, as objects.get and placeables.list give it.")] int From,
    [property: Description("The id of the moveable or static mesh that takes its place.")] int To,
    [property: Description("The slots of the rooms to replace in; every room when left out.")] IReadOnlyList<int>? Rooms = null,
    [property: Description("Replace only the objects that have this OCB (the search of Search and replace objects by id and OCB); any OCB when left out. For static meshes only in TRNG, where they have an OCB.")] int? Ocb = null);

/// <summary>The arguments of <c>objects.get-lua-properties</c>.</summary>
/// <param name="Target">The moveable or static mesh.</param>
public sealed record GetLuaPropertiesArguments(
    [property: Description("The moveable or static mesh: its room, index and fingerprint from objects.list, or its script id, or its Lua name.")] ObjectTarget Target);

/// <summary>One Lua property that <c>objects.set-lua-properties</c> sets.</summary>
/// <param name="Name">The internal name of the property.</param>
/// <param name="Value">The value as text, or <see langword="null"/> for the default.</param>
public sealed record LuaPropertyChange(
    [property: Description("The internal name of the property, as objects.get-lua-properties lists it (case ignored).")] string Name,
    [property: Description("The value as plain text in the format that objects.get-lua-properties gives for the property (true or false, a number, x, y, z, r, g, b, the name of an entry and so on); the Lua form that objects.get shows (TEN.Vec3(1, 2, 3)) is read too. Leave it out to reset the property to its default.")] string? Value = null);

/// <summary>The arguments of <c>objects.set-lua-properties</c>.</summary>
/// <param name="Target">The moveable or static mesh.</param>
/// <param name="Values">The properties to set.</param>
public sealed record SetLuaPropertiesArguments(
    [property: Description("The moveable or static mesh: its room, index and fingerprint from objects.list, or its script id, or its Lua name.")] ObjectTarget Target,
    [property: Description("The properties to set, each by its internal name with its value; a property that is left out keeps its value.")] IReadOnlyList<LuaPropertyChange> Values);
