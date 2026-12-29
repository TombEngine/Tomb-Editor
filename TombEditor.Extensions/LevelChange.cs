using System.Collections.Generic;
using System.Numerics;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// One change of a level. A later version can add some.
/// </summary>
public abstract record LevelChange
{
    private protected LevelChange()
    { }
}

/// <summary>
/// The values that an object gets. What is <see langword="null"/> stays as it is, or as the editor makes a new object. A value that the kind of the object or the engine of the level does not have is refused, unless the
/// object shows it already.
/// </summary>
public abstract record ObjectChange : LevelChange
{
    private protected ObjectChange()
    { }

    /// <summary>Gets the turn around the upright axis in degrees.</summary>
    public float? RotationY { get; init; }

    /// <summary>Gets the tilt up and down in degrees. It is from -90 to 90 for a light, a flyby camera and an imported geometry.</summary>
    public float? RotationX { get; init; }

    /// <summary>Gets the tilt to the side in degrees.</summary>
    public float? Roll { get; init; }

    /// <summary>Gets the scale, where 1 is the size of the model. A sphere volume is 128 units large at 1.</summary>
    public float? Scale { get; init; }

    /// <summary>Gets the size of a box volume in units.</summary>
    public Vector3? Size { get; init; }

    /// <summary>Gets red, green and blue, where 1 is the usual brightness and 2 the highest.</summary>
    public Vector3? Color { get; init; }

    /// <summary>
    /// Gets the type of a light (<c>Point</c>, <c>Shadow</c>, <c>Spot</c>, <c>Effect</c>, <c>Sun</c> or <c>FogBulb</c>), or the shape of a volume (<c>Box</c> or <c>Sphere</c>), which only a new one can get. Without it, a new light is a
    /// <c>Point</c> and a new volume a <c>Box</c>. A light that gets another type keeps all other values.
    /// </summary>
    public string? Type { get; init; }

    /// <summary>Gets the slot that a moveable, a static mesh or a sprite shows. It is of the kind of the object, and a wad of the level has it. That of a sprite is its sequence.</summary>
    public WadSlot? Slot { get; init; }

    /// <summary>Gets the OCB.</summary>
    public int? Ocb { get; init; }

    /// <summary>Gets the name for Lua scripts, which no other object may have. An empty text removes it.</summary>
    public string? LuaName { get; init; }

    /// <summary>
    /// Gets Lua properties for a moveable or a static mesh, by the names that the scripts use, with the values as Lua writes them: <c>true</c>, <c>12.5</c>, <c>"text"</c> or <c>TEN.Vec3(1,2,3)</c>. They are values and no
    /// expressions, so <c>TEN.Vec3(1,2,3) * 2</c> is refused. A <see langword="null"/> takes the own value away, and so does the value that the object would have without one. Properties that are not named stay.
    /// The slot of the object has to have them.
    /// </summary>
    public IReadOnlyDictionary<string, string?>? LuaProperties { get; init; }

    /// <summary>Gets the full path of the file for an imported geometry, or an empty text for none. The level has the file already; when it has it twice, the first one counts.</summary>
    public string? GeometryFile { get; init; }

    /// <summary>Gets the text of a memo.</summary>
    public string? Text { get; init; }

    /// <summary>Gets the number of the sound that a sound source plays. The sound catalogs of the level need not have it.</summary>
    public int? Sound { get; init; }

    /// <summary>Gets what only the kind of the object has, such as <see cref="LightSettings"/> for a light. What is <see langword="null"/> in it stays too.</summary>
    public ObjectSettings? Settings { get; init; }
}

/// <summary>
/// Changes an object. A ghost block has nothing but its <see cref="GhostBlockSettings"/> and stays on its sector, and <see cref="ChangePortal"/> and <see cref="ChangeTrigger"/> are for portals and triggers.
/// </summary>
/// <param name="Object">The object.</param>
public sealed record ChangeObject(ObjectId Object) : ObjectChange
{
    /// <summary>Gets the room that the object goes to. It keeps its place in the level, unless <see cref="Position"/> gives another one.</summary>
    public RoomId? Room { get; init; }

    /// <summary>Gets the place in the level, in units. It does not change the room, also when it is outside of it.</summary>
    public Vector3? Position { get; init; }
}

/// <summary>
/// Adds an object. In an engine whose objects have script numbers or names, it gets one as every new object does.
/// </summary>
/// <remarks>
/// A ghost block goes on the sector that the position is over, whatever its height. The sector has no ghost block yet and is no whole wall.
/// </remarks>
/// <param name="Kind">The kind. A moveable, a static mesh and a sprite need a <see cref="ObjectChange.Slot"/>. <see cref="AddPortal"/> and <see cref="AddTrigger"/> are for portals and triggers.</param>
/// <param name="Room">The room.</param>
/// <param name="Position">The place in the level, in units.</param>
public sealed record AddObject(LevelObjectKind Kind, RoomId Room, Vector3 Position) : ObjectChange
{
    /// <summary>Gets the id for the object, made with <see cref="ObjectId.CreateNew"/>, by which the other changes of the edit name it. Without it, the editor gives one.</summary>
    public ObjectId? Id { get; init; }
}

/// <summary>
/// Deletes an object and the triggers that point at it, except those that a <see cref="ChangeTrigger"/> of the same edit gives another target. <see cref="DeletePortal"/> and <see cref="DeleteTrigger"/> are for portals and triggers.
/// </summary>
/// <param name="Object">The object.</param>
public sealed record DeleteObject(ObjectId Object) : LevelChange;

/// <summary>
/// Changes the properties of a room. What is <see langword="null"/> stays as it is.
/// </summary>
/// <param name="Room">The room.</param>
public sealed record ChangeRoom(RoomId Room) : LevelChange
{
    /// <summary>Gets the name.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the tags, which replace the ones that the room has. Each is one word, which is stored in lower case.</summary>
    public IReadOnlyList<string>? Tags { get; init; }

    /// <summary>Gets whether the room is locked, which keeps it from being moved.</summary>
    public bool? IsLocked { get; init; }

    /// <summary>Gets how the room looks, sounds and plays. A flip room has settings of its own.</summary>
    public RoomSettings? Settings { get; init; }

    /// <summary>Gets the number of the flipmap that swaps the room with its flip room, from 0 to the highest one of the engine. Both rooms get it. A room without a flip room gets one with <see cref="AddFlipRoom"/>.</summary>
    public int? FlipMap { get; init; }
}

/// <summary>
/// Changes a sector. What is <see langword="null"/> stays as it is, except that it makes way for what is given, as in the work by hand: a split goes down with its floor, and a wall loses its diagonal steps.
/// </summary>
/// <remarks>
/// <para>
/// A value that is given is taken exactly, or the edit is refused with the reason. Nothing is rounded or moved without a word. The faces of the room are known only after the heights have changed, so a texture for a face that
/// the sector does not show then is left out, and <see cref="LevelEditOutcome.MissingFaces"/> names it.
/// </para>
/// <para>
/// Only this sector changes, not the one behind a portal and not the same sector of a flip room. At a portal in an outer wall, the height of the opening comes from the sector behind it, so a floor that runs through takes a
/// change of both.
/// </para>
/// <para>
/// A shape that another sector has can be refused. The work by hand and an edit of one surface put only that surface in order, so a sector can have a floor corner above a part of its ceiling, or a diagonal step that is the wrong way
/// round. Such a sector takes its own values back, which changes nothing, but an edit cannot give them to another one.
/// </para>
/// </remarks>
/// <param name="Room">The room.</param>
/// <param name="X">The place along X (<see cref="LevelSector.X"/>).</param>
/// <param name="Z">The place along Z (<see cref="LevelSector.Z"/>).</param>
public sealed record ChangeSector(RoomId Room, int X, int Z) : LevelChange
{
    /// <summary>
    /// Gets what the sector becomes. A sector of the outer wall stays one, and no other sector can become one. A diagonal wall stands along the step that the floor has or gets, or else at the highest corner of the floor.
    /// A diagonal wall that becomes a floor loses its steps, except where <see cref="SurfaceChange.Diagonal"/> names the corner that it has.
    /// </summary>
    /// <remarks>
    /// The floor of a new diagonal wall goes down where it would be above the ceiling, unless its heights are given or the ceiling gets new ones: the edit is refused then. In a step that stays when a diagonal wall becomes a
    /// floor, a flat half that is past the main half at both ends goes back to it.
    /// </remarks>
    public LevelSectorKind? Kind { get; init; }

    /// <summary>Gets the new shape of the floor.</summary>
    public SurfaceChange? Floor { get; init; }

    /// <summary>Gets the new shape of the ceiling.</summary>
    public SurfaceChange? Ceiling { get; init; }

    /// <summary>Gets the flags, which replace all that the sector has. A flag that the engine of the level does not know is refused, unless the sector has it already.</summary>
    public LevelSectorFlags? Flags { get; init; }

    /// <summary>
    /// Gets the textures of faces of the sector; all other faces keep theirs. A face can be named only once, and a texture is a part of a file that the level has loaded, inside its borders, with a blend mode of the engine.
    /// </summary>
    public IReadOnlyList<FaceTexture>? Textures { get; init; }
}

/// <summary>
/// Changes what the extension keeps in the level file, which <see cref="IOwnLevelData"/> reads. An edit can do it once.
/// </summary>
/// <param name="Data">The data, which replaces what was there with its lists, or <see langword="null"/> to keep nothing any more.</param>
/// <remarks>
/// <para>
/// The edit goes to the level that is open then. When the data was read and the work took a while, give the edit the <see cref="LevelEdit.ExpectedRevision"/> from before the reading, so it is refused when the user
/// has opened another level since.
/// </para>
/// <para>
/// A room or an object in the lists stays the same one when the level is saved, opened again, or changed: also a room that was turned, and a portal or a trigger that was cut with its room. A room that was merged into
/// another one means that one then, and a portal, a trigger or a ghost block that was split means one of its pieces. A deleted one is gone, and an undo of the delete brings it back. A copy is another one, and so is an object that was
/// cut and pasted. When a part of a room is split off, a trigger or a ghost block that ends up in the new room is gone for the data; a camera or another object that stands there stays the same one.
/// </para>
/// </remarks>
/// <example>
/// Notes for rooms, where a note names its room by the place in the list:
/// <code>
/// new ChangeOwnData(ExtensionData.FromText(1, JsonSerializer.Serialize(notes.Select(note => note.Text)))) { Rooms = [.. notes.Select(note => note.Room)] }
/// </code>
/// </example>
public sealed record ChangeOwnData(ExtensionData? Data) : LevelChange
{
    /// <summary>Gets the rooms that the data names, also ones that the same edit adds. A <see langword="null"/> keeps the place of a room that is gone.</summary>
    public IReadOnlyList<RoomId?> Rooms { get; init; } = [];

    /// <summary>Gets the objects, portals and triggers that the data names, also ones that the same edit adds. A <see langword="null"/> keeps the place of one that is gone.</summary>
    public IReadOnlyList<ObjectId?> Objects { get; init; } = [];
}
