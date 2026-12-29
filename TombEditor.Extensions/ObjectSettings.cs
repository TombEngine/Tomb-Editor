namespace TombEditor.Extensions;

/// <summary>
/// What only one kind of object has, as in the window of the object: <see cref="LightSettings"/>, <see cref="CameraSettings"/> and so on. In what was read, a value that the engine of the level or the type of the object does not have
/// is <see langword="null"/>. In a change, <see langword="null"/> leaves the value as it is, so the settings of one object can be given to another one of its kind.
/// </summary>
/// <remarks>
/// A value is refused when the engine of the level or the type of the object does not have it, or when it is out of the range that the window takes, unless the object has it already. A later version can add kinds of settings.
/// </remarks>
public abstract record ObjectSettings
{
    private protected ObjectSettings()
    { }
}

/// <summary>
/// What only a light has. Its direction is in <see cref="LevelObject.RotationY"/> and <see cref="LevelObject.RotationX"/>.
/// </summary>
/// <example>
/// Lamps that shine half as far:
/// <code>
/// LevelChange[] changes = [.. lamps.Select(lamp => new ChangeObject(lamp.Id) { Settings = new LightSettings { OuterRange = lamp.Settings is LightSettings { OuterRange: { } range } ? range / 2 : null } })];
/// </code>
/// </example>
public sealed record LightSettings : ObjectSettings
{
    /// <summary>Gets the strength, from -128 to 128. A light below 0 takes light away.</summary>
    public float? Intensity { get; init; }

    /// <summary>Gets the distance of full strength in sectors, from 0 to 256. A sun and a fog bulb have none.</summary>
    public float? InnerRange { get; init; }

    /// <summary>Gets the distance in sectors where the light ends, from 0 to 256. A sun has none.</summary>
    public float? OuterRange { get; init; }

    /// <summary>Gets the angle of the cone of full strength in degrees, from 0 to 180. Only a spot light has it.</summary>
    public float? InnerAngle { get; init; }

    /// <summary>Gets the angle of the whole cone in degrees, from 0 to 180. Only a spot light has it.</summary>
    public float? OuterAngle { get; init; }

    /// <summary>Gets how finely the light is worked out.</summary>
    public LevelLightQuality? Quality { get; init; }

    /// <summary>Gets whether the light is on.</summary>
    public bool? IsEnabled { get; init; }

    /// <summary>Gets whether the walls of the room stop the light.</summary>
    public bool? IsObstructed { get; init; }

    /// <summary>Gets whether the light is part of the light of the rooms.</summary>
    public bool? LightsRooms { get; init; }

    /// <summary>Gets whether the game lights the moveables with it.</summary>
    public bool? LightsMoveables { get; init; }

    /// <summary>Gets whether it lights imported geometry.</summary>
    public bool? LightsImportedGeometry { get; init; }

    /// <summary>Gets whether objects cast shadows in it while the game runs.</summary>
    public bool? CastsShadows { get; init; }
}

/// <summary>
/// How finely a light is worked out.
/// </summary>
public enum LevelLightQuality
{
    /// <summary>As the settings of the level say.</summary>
    Default,

    /// <summary>Low.</summary>
    Low,

    /// <summary>Medium.</summary>
    Medium,

    /// <summary>High.</summary>
    High
}

/// <summary>
/// What only a moveable has.
/// </summary>
public sealed record MoveableSettings : ObjectSettings
{
    /// <summary>Gets the code bits, which are on in the game from the start, as a number from 0 to 31.</summary>
    public int? CodeBits { get; init; }

    /// <summary>Gets whether it is invisible until a trigger shows it.</summary>
    public bool? IsInvisible { get; init; }

    /// <summary>Gets whether its body goes away after its death. An engine has this or <see cref="HasNoReflection"/>.</summary>
    public bool? ClearsBody { get; init; }

    /// <summary>Gets whether mirrors do not show it.</summary>
    public bool? HasNoReflection { get; init; }
}

/// <summary>
/// What only a camera has.
/// </summary>
public sealed record CameraSettings : ObjectSettings
{
    /// <summary>Gets the mode.</summary>
    public LevelCameraMode? Mode { get; init; }

    /// <summary>Gets how slowly the view goes to the camera, from 0 to 31.</summary>
    public int? MoveTimer { get; init; }

    /// <summary>Gets whether the view glides back from the camera.</summary>
    public bool? GlidesOut { get; init; }
}

/// <summary>
/// The modes of a camera.
/// </summary>
public enum LevelCameraMode
{
    /// <summary>The usual one.</summary>
    Default,

    /// <summary>The view stays with the camera.</summary>
    Locked,

    /// <summary>A sniper looks through it.</summary>
    Sniper
}

/// <summary>
/// What only a camera of a flyby has. Its direction is in <see cref="LevelObject.RotationY"/>, <see cref="LevelObject.RotationX"/> and <see cref="LevelObject.Roll"/>.
/// </summary>
/// <remarks>
/// The editor does not number the cameras of an edit again: an extension that puts one between two others gives the later ones their new numbers.
/// </remarks>
public sealed record FlybyCameraSettings : ObjectSettings
{
    /// <summary>Gets the number of the flyby, from 0 to the highest one of the engine.</summary>
    public int? Sequence { get; init; }

    /// <summary>Gets the place in the flyby, from 0 to 255.</summary>
    public int? Number { get; init; }

    /// <summary>Gets the timer, from -32768 to 32767. What it means depends on the flags.</summary>
    public int? Timer { get; init; }

    /// <summary>Gets the 16 flags as a number, with flag 0 as the lowest bit. What a flag means depends on the engine.</summary>
    public int? Flags { get; init; }

    /// <summary>Gets the speed, from 0 to 100.</summary>
    public float? Speed { get; init; }

    /// <summary>Gets the field of view in degrees, from 0 to 179.99.</summary>
    public float? FieldOfView { get; init; }

    /// <summary>Gets which parts of the picture are out of focus.</summary>
    public LevelFocus? Focus { get; init; }

    /// <summary>Gets the distance of what is in focus in units, from 0 to 1000000.</summary>
    public float? FocusDistance { get; init; }

    /// <summary>Gets the depth of what is in focus in units, from 0 to 1000000.</summary>
    public float? FocusRange { get; init; }

    /// <summary>Gets how much the other parts are out of focus, from 0 to 1.</summary>
    public float? FocusStrength { get; init; }
}

/// <summary>
/// Which parts of the picture of a flyby camera are out of focus.
/// </summary>
public enum LevelFocus
{
    /// <summary>None.</summary>
    None,

    /// <summary>Everything outside of the range.</summary>
    Full,

    /// <summary>What is nearer.</summary>
    Front,

    /// <summary>What is farther away.</summary>
    Back
}

/// <summary>
/// What only a sink has.
/// </summary>
public sealed record SinkSettings : ObjectSettings
{
    /// <summary>Gets the strength, from 1 to 32.</summary>
    public int? Strength { get; init; }
}

/// <summary>
/// What only a sound source has besides its <see cref="LevelObject.Sound"/>.
/// </summary>
public sealed record SoundSourceSettings : ObjectSettings
{
    /// <summary>Gets when it plays.</summary>
    public LevelSoundPlay? Play { get; init; }
}

/// <summary>
/// When a sound source plays.
/// </summary>
public enum LevelSoundPlay
{
    /// <summary>Always.</summary>
    Always,

    /// <summary>While its room is not flipped.</summary>
    OnlyInBaseRoom,

    /// <summary>While its room is flipped.</summary>
    OnlyInFlipRoom,

    /// <summary>As its place says: in a room with a flip room or in a flip room only then, else always.</summary>
    Automatic
}

/// <summary>
/// What only a sprite has besides the sequence, which is its <see cref="LevelObject.Slot"/>.
/// </summary>
public sealed record SpriteSettings : ObjectSettings
{
    /// <summary>Gets the picture of the sequence, from 0.</summary>
    public int? Frame { get; init; }
}

/// <summary>
/// What only an imported geometry has besides its <see cref="LevelObject.GeometryFile"/>.
/// </summary>
public sealed record ImportedGeometrySettings : ObjectSettings
{
    /// <summary>Gets where its light comes from.</summary>
    public LevelGeometryLight? Light { get; init; }

    /// <summary>Gets whether its edges stay sharp in the light.</summary>
    public bool? HasSharpEdges { get; init; }

    /// <summary>Gets whether the editor hides it. The game shows it all the same.</summary>
    public bool? IsHidden { get; init; }

    /// <summary>Gets whether its half transparent pixels are cut off instead of blended.</summary>
    public bool? HasAlphaTest { get; init; }
}

/// <summary>
/// Where the light of an imported geometry comes from.
/// </summary>
public enum LevelGeometryLight
{
    /// <summary>It has no light.</summary>
    None,

    /// <summary>From the colors of its vertices.</summary>
    VertexColors,

    /// <summary>From the lights of its room.</summary>
    RoomLights,

    /// <summary>From its own color alone.</summary>
    OwnColor
}

/// <summary>
/// What only a volume has. Its shape is its <see cref="LevelObject.Type"/>.
/// </summary>
public sealed record VolumeSettings : ObjectSettings
{
    /// <summary>Gets the name of the event set, or an empty text for none. In a change, the level has one set with this name.</summary>
    public string? EventSet { get; init; }

    /// <summary>Gets whether the volume is on.</summary>
    public bool? IsEnabled { get; init; }

    /// <summary>Gets whether it also notices what is in the rooms beside its own.</summary>
    public bool? DetectsInAdjacentRooms { get; init; }
}

/// <summary>
/// What only a memo has besides its <see cref="LevelObject.Text"/>.
/// </summary>
public sealed record MemoSettings : ObjectSettings
{
    /// <summary>Gets whether the text shows also while the memo is not selected.</summary>
    public bool? IsAlwaysShown { get; init; }
}

/// <summary>
/// What a ghost block has: how far it moves the floor and the ceiling of its sector for the collision.
/// </summary>
/// <remarks>
/// The <see cref="LevelSurface.Heights"/> are the units by which each corner goes up. <see cref="LevelSurface.Diagonal"/> cuts the surface with a diagonal of the ghost block, and then <see cref="LevelSurface.Step"/> has the units for the
/// other half at the ends of the diagonal; without it, both go as far as the corner across. A ghost block has no splits and no fold. In a change, a surface that is given replaces the whole one.
/// </remarks>
public sealed record GhostBlockSettings : ObjectSettings
{
    /// <summary>Gets how it moves the floor.</summary>
    public LevelSurface? Floor { get; init; }

    /// <summary>Gets how it moves the ceiling.</summary>
    public LevelSurface? Ceiling { get; init; }

    /// <summary>Gets whether the main half of the diagonal is a wall. The floor and the ceiling have the same diagonal then.</summary>
    public bool? HasWallHalf { get; init; }
}
