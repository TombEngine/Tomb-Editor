using System.Collections.Generic;
using System.Numerics;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// Names an object while the editor runs, also after it was deleted and the delete undone. The number says nothing else, is not saved with the level (<see cref="ChangeOwnData.Objects"/> is for that) and is never given twice.
/// </summary>
/// <param name="Number">The number.</param>
public readonly record struct ObjectId(long Number)
{
    /// <summary>Makes an id for an object, a portal or a trigger that an edit adds, so that the other changes of the edit can name it. It can be used on any thread.</summary>
    /// <returns>The id. It is the one of the object once the edit was applied, and names nothing until then.</returns>
    public static ObjectId CreateNew()
        => new(NewIds.Next());
}

/// <summary>
/// The kinds of objects in a level. A later version can add some.
/// </summary>
public enum LevelObjectKind
{
    /// <summary>A kind that has no name here yet.</summary>
    Other,

    /// <summary>A moveable of a wad.</summary>
    Moveable,

    /// <summary>A static mesh of a wad.</summary>
    Static,

    /// <summary>A geometry from a model file.</summary>
    ImportedGeometry,

    /// <summary>A sprite.</summary>
    Sprite,

    /// <summary>A light.</summary>
    Light,

    /// <summary>A camera.</summary>
    Camera,

    /// <summary>A camera of a flyby.</summary>
    FlybyCamera,

    /// <summary>A sink.</summary>
    Sink,

    /// <summary>A sound source.</summary>
    SoundSource,

    /// <summary>A volume.</summary>
    Volume,

    /// <summary>A memo of the level builder.</summary>
    Memo,

    /// <summary>A ghost block.</summary>
    GhostBlock,

    /// <summary>A trigger.</summary>
    Trigger,

    /// <summary>A portal.</summary>
    Portal
}

/// <summary>
/// An object of a level. What an object does not have is <see langword="null"/>.
/// </summary>
public sealed record LevelObject
{
    /// <summary>Gets the id.</summary>
    public required ObjectId Id { get; init; }

    /// <summary>Gets the kind.</summary>
    public required LevelObjectKind Kind { get; init; }

    /// <summary>Gets the room that the object is in.</summary>
    public required RoomId Room { get; init; }

    /// <summary>Gets the text that the editor shows for the object in its lists. It is for people: what it says and how changes with the versions of the editor.</summary>
    public required string Description { get; init; }

    /// <summary>Gets the place in the level, in units. An object that lies on sectors has an <see cref="Area"/> instead.</summary>
    public Vector3? Position { get; init; }

    /// <summary>Gets the sectors of its room that the object lies on: a trigger, a portal or a ghost block.</summary>
    public SectorArea? Area { get; init; }

    /// <summary>Gets the turn around the upright axis in degrees.</summary>
    public float? RotationY { get; init; }

    /// <summary>Gets the tilt up and down in degrees.</summary>
    public float? RotationX { get; init; }

    /// <summary>Gets the tilt to the side in degrees.</summary>
    public float? Roll { get; init; }

    /// <summary>Gets the scale, where 1 is the size of the model. A sphere volume is 128 units large at 1.</summary>
    public float? Scale { get; init; }

    /// <summary>Gets the size of a box volume in units.</summary>
    public Vector3? Size { get; init; }

    /// <summary>Gets red, green and blue, where 1 is the usual brightness and 2 the highest.</summary>
    public Vector3? Color { get; init; }

    /// <summary>Gets the slot of the wad that the object shows. The wads of the level need not have it.</summary>
    public WadSlot? Slot { get; init; }

    /// <summary>Gets the full path of the file that an imported geometry comes from.</summary>
    public string? GeometryFile { get; init; }

    /// <summary>Gets the OCB.</summary>
    public int? Ocb { get; init; }

    /// <summary>Gets the name for Lua scripts.</summary>
    public string? LuaName { get; init; }

    /// <summary>Gets the number for scripts.</summary>
    public uint? ScriptId { get; init; }

    /// <summary>Gets the type of a light or of a trigger, such as <c>Point</c> or <c>Switch</c>, or the shape of a volume, <c>Box</c> or <c>Sphere</c>.</summary>
    public string? Type { get; init; }

    /// <summary>Gets the Lua properties that a moveable or a static mesh has of its own, by the names that the scripts use, with the values as Lua writes them. The others follow the wad or the engine. It is <see langword="null"/> in an engine without them.</summary>
    public IReadOnlyDictionary<string, string>? LuaProperties { get; init; }

    /// <summary>Gets the text of a memo.</summary>
    public string? Text { get; init; }

    /// <summary>Gets the number of the sound that a sound source plays.</summary>
    public int? Sound { get; init; }

    /// <summary>Gets what only the kind of the object has, such as <see cref="LightSettings"/> for a light, or <see langword="null"/> for a kind that has nothing more.</summary>
    public ObjectSettings? Settings { get; init; }

    /// <summary>Gets the object that a trigger works on. <see cref="Trigger"/> has all that it points at.</summary>
    public ObjectId? TargetObject { get; init; }

    /// <summary>Gets the room that a portal leads to, or that a trigger works on.</summary>
    public RoomId? TargetRoom { get; init; }

    /// <summary>Gets what a trigger does.</summary>
    public LevelTrigger? Trigger { get; init; }

    /// <summary>Gets what a portal has besides its sectors and its target.</summary>
    public LevelPortal? Portal { get; init; }
}
