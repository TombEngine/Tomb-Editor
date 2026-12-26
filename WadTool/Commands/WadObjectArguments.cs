#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Serialization;
using TombLib.Graphics;
using TombLib.LevelData.Analysis;
using TombLib.Wad;

namespace WadTool.Commands;

/// <summary>The arguments of the reads of one object: <c>object.get</c>, <c>textures.list</c> and <c>animations.list</c>.</summary>
/// <param name="Id">The object.</param>
/// <param name="Area">The wad: <c>destination</c> (the default) or <c>source</c>.</param>
public sealed record ObjectArguments(
    [property: Description("The object, by kind and slot as objects.list names it.")] WadObjectIdArgument Id,
    [property: Description("The wad that holds the object: destination (the default) or source.")] string? Area = null);

/// <summary>The arguments of <c>object.create</c>.</summary>
/// <param name="Id">The kind and the slot of the new object; the slot must be free.</param>
public sealed record CreateObjectArguments(
    [property: Description("The kind and the slot of the new object in the destination wad; the slot must be free. A moveable starts with one bone with a placeholder cube mesh, a static with an empty mesh and a sprite sequence with no sprites.")] WadObjectIdArgument Id);

/// <summary>One object that <c>object.copy</c> copies.</summary>
/// <param name="Id">The object in the wad that the copy reads.</param>
/// <param name="To">The slot in the destination wad, or <see langword="null"/> for the slot that the copy chooses.</param>
public sealed record CopyObjectItem(
    [property: Description("The object to copy, in the wad that from names.")] WadObjectIdArgument Id,
    [property: Description("The slot in the destination wad, of the same kind. Without it the object keeps its slot, or a moveable that goes from an older game into a TombEngine wad, or the other way round, takes its compatible slot; a moveable with several compatible slots or with none needs it.")] WadObjectIdArgument? To = null);

/// <summary>The arguments of <c>object.copy</c>.</summary>
/// <param name="Objects">The objects to copy.</param>
/// <param name="From">The wad to copy from: <c>source</c> (the default) or <c>destination</c>.</param>
/// <param name="Replace">Whether an object may replace an object that is in its slot of the destination wad.</param>
/// <param name="UseReferenceLara">Whether Lara of an older game is replaced by the Lara of the reference TombEngine wad when she is copied into a TombEngine wad.</param>
public sealed record CopyObjectsArguments(
    [property: Description("The objects to copy into the destination wad, each with the slot it goes to.")] IReadOnlyList<CopyObjectItem> Objects,
    [property: Description("The wad to copy from: source (the default) or destination, which copies an object of the destination wad into another slot of it.")] string? From = null,
    [property: Description("Whether a copy may replace the object that is in its slot of the destination wad. Without it an occupied slot refuses the command and nothing is copied.")] bool Replace = false,
    [property: Description("When Lara (moveable 0) of an older game is copied into a TombEngine wad: whether she is replaced by the Lara of the reference TombEngine wad that comes with WadTool, because the old Lara is not compatible. Without it she is copied with her own meshes and animations.")] bool UseReferenceLara = false);

/// <summary>One object that <c>object.copy</c> copied.</summary>
/// <param name="From">The object that was copied.</param>
/// <param name="To">The object in the destination wad.</param>
public sealed record CopiedObject(
    [property: Description("The object that was copied, in the wad that it was copied from.")] WadObjectIdArgument From,
    [property: Description("The copy in the destination wad.")] WadObjectSummary To);

/// <summary>What <c>object.copy</c> answers.</summary>
/// <param name="Copied">The objects that were copied.</param>
/// <param name="Replaced">The objects of the destination wad that a copy replaced.</param>
/// <param name="TexturesConsolidated">Whether the textures of the copies were packed into shared pages, which the options of WadTool ask for.</param>
/// <param name="Warnings">The warnings of the copy; empty when there are none.</param>
public sealed record CopyObjectsResult(
    [property: Description("The objects that were copied, each with the slot that it went to.")] IReadOnlyList<CopiedObject> Copied,
    [property: Description("The objects of the destination wad that a copy replaced; empty when no slot was occupied.")] IReadOnlyList<WadObjectSummary> Replaced,
    [property: Description("Whether the textures of the copies were packed into shared texture pages, which the user's options ask for after a copy.")] bool TexturesConsolidated,
    [property: Description("Warnings of the copy, for example that Lara of an older game was copied with her own meshes and animations into a TombEngine wad, where she does not work; empty when there are none.")] IReadOnlyList<string> Warnings) : WadEditAnswer;

/// <summary>A Lua property of an object: its name and its value in the Lua text form.</summary>
/// <param name="Name">The internal name of the property.</param>
/// <param name="Value">The value in the Lua text form, or <see langword="null"/> to remove the value.</param>
public sealed record LuaPropertyValue(
    [property: Description("The internal name of the property, as availableLuaProperties of object.get lists it.")] string Name,
    [property: Description("The value as Lua text, for example true, 42, 1.5, \"text\" or TEN.Vec3(0, 256, 0). Null removes the value, so the default of the property applies.")] string? Value);

/// <summary>The arguments of <c>object.setLuaProperties</c>.</summary>
/// <param name="Id">The moveable or static of the destination wad.</param>
/// <param name="Values">The values to set or remove.</param>
/// <param name="ClearOthers">Whether the values that are not named are removed.</param>
public sealed record SetLuaPropertiesArguments(
    [property: Description("The moveable or the static of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The values to set, or to remove with a null value. Each name must be one of availableLuaProperties of object.get, and each value must fit the type of the property.")] IReadOnlyList<LuaPropertyValue> Values,
    [property: Description("Whether the values of the object that are not named are removed too.")] bool ClearOthers = false);

/// <summary>A box in world units, as a static mesh has two of.</summary>
/// <param name="MinX">The smallest X.</param>
/// <param name="MinY">The smallest Y.</param>
/// <param name="MinZ">The smallest Z.</param>
/// <param name="MaxX">The largest X.</param>
/// <param name="MaxY">The largest Y.</param>
/// <param name="MaxZ">The largest Z.</param>
public sealed record BoxValue(
    [property: Description("The smallest X, in world units (1024 per sector).")] float MinX,
    [property: Description("The smallest Y, in world units: the bottom, since a larger Y is higher.")] float MinY,
    [property: Description("The smallest Z, in world units.")] float MinZ,
    [property: Description("The largest X, in world units.")] float MaxX,
    [property: Description("The largest Y, in world units: the top.")] float MaxY,
    [property: Description("The largest Z, in world units.")] float MaxZ);

/// <summary>The arguments of <c>static.setProperties</c>.</summary>
/// <param name="Id">The static of the destination wad.</param>
/// <param name="VisibilityBox">The new visibility box, or <see langword="null"/> to keep it.</param>
/// <param name="CollisionBox">The new collision box, or <see langword="null"/> to keep it.</param>
/// <param name="FitVisibilityBoxToMesh">Whether the visibility box becomes the bounds of the mesh.</param>
/// <param name="FitCollisionBoxToMesh">Whether the collision box becomes the bounds of the mesh.</param>
/// <param name="AmbientLight">The new ambient light, or <see langword="null"/> to keep it.</param>
/// <param name="Shatter">Whether the static shatters, or <see langword="null"/> to keep it.</param>
/// <param name="ShatterSoundId">The sound of the shatter, or <see langword="null"/> to keep it.</param>
public sealed record SetStaticPropertiesArguments(
    [property: Description("The static of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The new visibility box, in world units; without it the box stays. The level file holds no side beyond 32767 units from the origin.")] BoxValue? VisibilityBox = null,
    [property: Description("The new collision box, in world units, within the same limit; without it the box stays.")] BoxValue? CollisionBox = null,
    [property: Description("Whether the visibility box becomes the bounds of the mesh; it cannot be combined with visibilityBox.")] bool FitVisibilityBoxToMesh = false,
    [property: Description("Whether the collision box becomes the bounds of the mesh; it cannot be combined with collisionBox.")] bool FitCollisionBoxToMesh = false,
    [property: Description("The ambient light of the static, from 0 (dark) to 255 (bright); it lights a mesh with dynamic lighting (normals). Without it the value stays.")] int? AmbientLight = null,
    [property: Description("Whether the static shatters when it is shot or hit; without it the value stays.")] bool? Shatter = null,
    [property: Description("The id of the sound of the shatter in the sound catalog of the level, or -1 for the default sound; without it the value stays.")] int? ShatterSoundId = null);

/// <summary>A mesh, as the reads of the objects answer it.</summary>
/// <param name="Name">The name of the mesh.</param>
/// <param name="Vertices">The number of vertices.</param>
/// <param name="Polygons">The number of polygons.</param>
/// <param name="Lighting">The lighting type: <c>normals</c> or <c>vertexColors</c>.</param>
/// <param name="Hidden">Whether the mesh is hidden in the game.</param>
/// <param name="Bounds">The bounds of the vertices.</param>
/// <param name="Sphere">The bounding sphere.</param>
public sealed record MeshSummary(
    [property: Description("The name of the mesh.")] string Name,
    [property: Description("The number of vertices.")] int Vertices,
    [property: Description("The number of polygons (triangles and quads).")] int Polygons,
    [property: Description("The lighting type: normals (dynamic lighting) or vertexColors (static lighting); lighting.toNormals and lighting.toVertexColors change it.")] string Lighting,
    [property: Description("Whether the mesh is hidden in the game; mesh.setProperties changes it.")] bool Hidden,
    [property: Description("The bounds of the vertices, in world units.")] BoxValue Bounds,
    [property: Description("The bounding sphere, which the game hits and lights the mesh by; mesh.setProperties changes it.")] SphereValue Sphere);

/// <summary>A bone of a moveable, as <c>object.get</c> answers it.</summary>
/// <param name="Index">The index of the bone, which <c>mesh.import</c> and <c>mesh.export</c> take.</param>
/// <param name="Name">The name of the bone.</param>
/// <param name="Link">How the bone links to the bones before it.</param>
/// <param name="Parent">The index of the parent bone.</param>
/// <param name="OffsetX">The offset from the parent bone on X.</param>
/// <param name="OffsetY">The offset from the parent bone on Y.</param>
/// <param name="OffsetZ">The offset from the parent bone on Z.</param>
/// <param name="Mesh">The mesh of the bone.</param>
public sealed record BoneSummary(
    [property: Description("The index of the bone, which mesh.import and mesh.export take; bone 0 is the root.")] int Index,
    [property: Description("The name of the bone.")] string Name,
    [property: Description("How the bone links to the bones before it, the stack operation of the classic games: notUseStack (child of the previous bone), push (the same, and the previous bone is remembered), pop (child of the bone that was remembered last, which is forgotten) or read (the same, but it stays remembered); skeleton.setBones changes it.")] string Link,
    [property: Description("The index of the parent bone, which the links of the bones give, or null for the root and for a bone that hangs on nothing because of a wrong link.")] int? Parent,
    [property: Description("The offset from the parent bone on X, in world units.")] float OffsetX,
    [property: Description("The offset from the parent bone on Y, in world units.")] float OffsetY,
    [property: Description("The offset from the parent bone on Z, in world units.")] float OffsetZ,
    [property: Description("The mesh of the bone.")] MeshSummary Mesh);

/// <summary>What <c>object.get</c> answers about a moveable.</summary>
/// <param name="Bones">The bones, in order.</param>
/// <param name="BonesFingerprint">The fingerprint of the bones.</param>
/// <param name="Skin">The skin mesh, or <see langword="null"/> when the moveable has none.</param>
/// <param name="Animations">The number of animations.</param>
public sealed record MoveableDetails(
    [property: Description("The bones of the skeleton, in order, each with its mesh.")] IReadOnlyList<BoneSummary> Bones,
    [property: Description("The fingerprint of the order, names, links and offsets of the bones, which the skeleton commands take.")] string BonesFingerprint,
    [property: Description("The skin mesh (TombEngine), or null when the moveable has none.")] MeshSummary? Skin,
    [property: Description("The number of animations; animations.list lists them.")] int Animations);

/// <summary>What <c>object.get</c> answers about a static mesh.</summary>
/// <param name="Mesh">The mesh.</param>
/// <param name="VisibilityBox">The visibility box.</param>
/// <param name="CollisionBox">The collision box.</param>
/// <param name="AmbientLight">The ambient light.</param>
/// <param name="Shatter">Whether the static shatters.</param>
/// <param name="ShatterSoundId">The sound of the shatter.</param>
/// <param name="Lights">The lights of the static.</param>
public sealed record StaticDetails(
    [property: Description("The mesh of the static.")] MeshSummary Mesh,
    [property: Description("The box that decides when the static is drawn, in world units.")] BoxValue VisibilityBox,
    [property: Description("The box that Lara collides with, in world units.")] BoxValue CollisionBox,
    [property: Description("The ambient light, from 0 (dark) to 255 (bright).")] int AmbientLight,
    [property: Description("Whether the static shatters when it is shot or hit.")] bool Shatter,
    [property: Description("The id of the sound of the shatter, or -1 for the default sound.")] int ShatterSoundId,
    [property: Description("The lights that light the vertices of the static; static.setLights takes them in this shape.")] IReadOnlyList<StaticLight> Lights);

/// <summary>A sprite of a sprite sequence.</summary>
/// <param name="Index">The index of the sprite in the sequence.</param>
/// <param name="Width">The width of its image.</param>
/// <param name="Height">The height of its image.</param>
/// <param name="Left">The left edge of its alignment rectangle.</param>
/// <param name="Top">The top edge of its alignment rectangle.</param>
/// <param name="Right">The right edge of its alignment rectangle.</param>
/// <param name="Bottom">The bottom edge of its alignment rectangle.</param>
public sealed record SpriteSummary(
    [property: Description("The index of the sprite in the sequence.")] int Index,
    [property: Description("The width of its image, in pixels.")] int Width,
    [property: Description("The height of its image, in pixels.")] int Height,
    [property: Description("The left edge of the rectangle that the game draws the sprite in, in world units from the point of the sprite (negative is to the left).")] int Left,
    [property: Description("The top edge of that rectangle, in world units from the point of the sprite (negative is above it).")] int Top,
    [property: Description("The right edge of that rectangle, in world units from the point of the sprite.")] int Right,
    [property: Description("The bottom edge of that rectangle, in world units from the point of the sprite (0 when the sprite stands on the point).")] int Bottom);

/// <summary>A Lua property that an object can have, from the property catalogs.</summary>
/// <param name="Name">The internal name.</param>
/// <param name="DisplayName">The name that the property grid shows.</param>
/// <param name="Type">The type of the value.</param>
/// <param name="Description">What the property does.</param>
/// <param name="DefaultValue">The default value in the Lua text form.</param>
public sealed record LuaPropertyInfo(
    [property: Description("The internal name, which object.setLuaProperties takes.")] string Name,
    [property: Description("The name that the property grid shows to the user.")] string DisplayName,
    [property: Description("The type of the value: bool, int, float, string, vec2, vec3, rotation, color, time or enum.")] string Type,
    [property: Description("What the property does.")] string Description,
    [property: Description("The default value as Lua text.")] string DefaultValue);

/// <summary>What <c>object.get</c>, <c>object.create</c> and the commands that change one object answer.</summary>
/// <param name="Area">The wad of the object.</param>
/// <param name="Id">The object.</param>
/// <param name="Name">The name of its slot.</param>
/// <param name="Moveable">The details of a moveable, or <see langword="null"/>.</param>
/// <param name="Static">The details of a static, or <see langword="null"/>.</param>
/// <param name="Sprites">The sprites of a sprite sequence, or <see langword="null"/>.</param>
/// <param name="LuaProperties">The Lua properties that are set.</param>
/// <param name="AvailableLuaProperties">The Lua properties that the catalogs define for the object.</param>
/// <param name="Size">The size of a moveable or a static, or <see langword="null"/>.</param>
/// <param name="Warning">What the game gets wrong because the object reaches too far from its origin (<see cref="ObjectReach"/>) or because the boxes of its animations do not fit an imported mesh, or <see langword="null"/>.</param>
/// <param name="Scale">The scale since the original size, or <see langword="null"/> when the object has its original size.</param>
/// <param name="MirroredAxes">The axes on which an import changed the sign, or <see langword="null"/> outside the answer of an import.</param>
public sealed record ObjectDetails(
    [property: Description("The wad of the object: destination or source.")] string Area,
    [property: Description("The object, by kind and slot.")] WadObjectIdArgument Id,
    [property: Description("The name of the slot in the game version of the wad.")] string Name,
    [property: Description("The details of a moveable; null for another kind.")] MoveableDetails? Moveable,
    [property: Description("The details of a static; null for another kind.")] StaticDetails? Static,
    [property: Description("The sprites of a sprite sequence; null for another kind.")] IReadOnlyList<SpriteSummary>? Sprites,
    [property: Description("The Lua properties that are set on the object (for TombEngine and TRX), as Lua text.")] IReadOnlyList<LuaPropertyValue> LuaProperties,
    [property: Description("The Lua properties that the property catalogs define for the object; empty when the game version or the object has none.")] IReadOnlyList<LuaPropertyInfo> AvailableLuaProperties,
    [property: Description("The size of a static, and of a moveable in its first key frame; left out for an object without a mesh.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    MeasuredSize? Size = null,
    [property: Description("What the game gets wrong because the object reaches more than 32767 units from its origin, and in the answer of mesh.import also that the boxes of the animations do not fit the new mesh; left out when nothing is.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Warning = null,
    [property: Description("The scale that a resize left, counted from the original size; left out when the object has its original size. model.resize with ofOriginal and factor 1 takes it back.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    ScaleValue? Scale = null,
    [property: Description("Only in the answers of static.import and mesh.import: the axes (x, y, z) on which the preset changed the sign of every position of the file; empty when it changed none.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? MirroredAxes = null) : WadEditAnswer;
