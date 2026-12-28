namespace TombEditor.Extensions;

/// <summary>
/// What a trigger does and when. In a change, <see langword="null"/> leaves a value as it is, so what was read from one trigger can be given to another one.
/// </summary>
/// <remarks>
/// <para>
/// Which target, timer and extra value a trigger can have depends on the engine, on its types and on the other values, as in the trigger window: an edit takes what the window offers for the level, and refuses the rest. The names
/// of the numbers of flip effects, actions and conditions are those of the window too.
/// </para>
/// <para>
/// A sector of the game has one type, one timer, one set of code bits and one one-shot flag for all its triggers. <see cref="LevelSector.Triggers"/> has them in their order.
/// </para>
/// </remarks>
public sealed record LevelTrigger
{
    /// <summary>Gets what sets the trigger off.</summary>
    public LevelTriggerType? Type { get; init; }

    /// <summary>Gets what the trigger does.</summary>
    public LevelTriggerTargetType? TargetType { get; init; }

    /// <summary>
    /// Gets what the trigger works on: an object, a room, the number of a flipmap, of a flip effect, of an audio track and so on, or the name of an event set. A condition and an action take from it what their number, the
    /// <see cref="Timer"/>, asks for.
    /// </summary>
    public TriggerValue? Target { get; init; }

    /// <summary>Gets the timer. For a condition and an action it is their number, for a flip effect it is what the effect asks for, and for an event set the number of the event.</summary>
    public TriggerValue? Timer { get; init; }

    /// <summary>Gets the extra value, which only flip effects, actions and conditions of TRNG have.</summary>
    public TriggerValue? Extra { get; init; }

    /// <summary>Gets the code bits, the buttons 1 to 5 of the trigger window: from 0 to 31, where the button 1 counts 1 and the button 5 counts 16.</summary>
    public int? CodeBits { get; init; }

    /// <summary>Gets whether the trigger works only once.</summary>
    public bool? IsOneShot { get; init; }

    /// <summary>Gets the number of the TRNG plugin that the flip effect, the action or the condition comes from, 0 for TRNG itself.</summary>
    public int? Plugin { get; init; }
}

/// <summary>
/// What sets a trigger off. A later version can add some.
/// </summary>
public enum LevelTriggerType
{
    /// <summary>Lara is in the sector.</summary>
    Trigger,

    /// <summary>Lara stands on the floor.</summary>
    Pad,

    /// <summary>A switch is used.</summary>
    Switch,

    /// <summary>A key or a puzzle item is used.</summary>
    Key,

    /// <summary>An item is picked up.</summary>
    Pickup,

    /// <summary>An object other than Lara is in the sector.</summary>
    Heavy,

    /// <summary>Lara stands on the floor, which turns the target off.</summary>
    Antipad,

    /// <summary>Lara has a weapon drawn.</summary>
    Combat,

    /// <summary>Nothing. It marks the sector for bridges and the like.</summary>
    Dummy,

    /// <summary>Lara is in the sector, which turns the target off.</summary>
    Antitrigger,

    /// <summary>An object other than Lara uses a switch.</summary>
    HeavySwitch,

    /// <summary>An object other than Lara is in the sector, which turns the target off.</summary>
    HeavyAntitrigger,

    /// <summary>A condition of TRNG, which the other triggers of the sector wait for.</summary>
    Condition,

    /// <summary>The skeleton is in the sector.</summary>
    Skeleton,

    /// <summary>Lara is on a tightrope.</summary>
    TightRope,

    /// <summary>Lara crawls or crouches.</summary>
    Crawl,

    /// <summary>Lara climbs.</summary>
    Climb,

    /// <summary>Lara swings along the ceiling.</summary>
    Monkey
}

/// <summary>
/// What a trigger does. A later version can add some.
/// </summary>
public enum LevelTriggerTargetType
{
    /// <summary>It turns a moveable on or off.</summary>
    Object,

    /// <summary>It shows the view of a camera.</summary>
    Camera,

    /// <summary>It lets a sink pull.</summary>
    Sink,

    /// <summary>It swaps the rooms of a flipmap.</summary>
    FlipMap,

    /// <summary>It turns a flipmap on.</summary>
    FlipOn,

    /// <summary>It turns a flipmap off.</summary>
    FlipOff,

    /// <summary>It lets the camera look at an object.</summary>
    Target,

    /// <summary>It ends the level.</summary>
    FinishLevel,

    /// <summary>It plays an audio track.</summary>
    PlayAudio,

    /// <summary>It runs a flip effect.</summary>
    FlipEffect,

    /// <summary>It counts a secret.</summary>
    Secret,

    /// <summary>It runs an action of TRNG.</summary>
    Action,

    /// <summary>It starts a flyby.</summary>
    FlybyCamera,

    /// <summary>The value of a condition of TRNG.</summary>
    Parameter,

    /// <summary>It plays a film.</summary>
    Fmv,

    /// <summary>It gives the sector a longer timer.</summary>
    TimerField,

    /// <summary>It runs an event set of volumes.</summary>
    VolumeEvent,

    /// <summary>It runs a global event set.</summary>
    GlobalEvent
}
