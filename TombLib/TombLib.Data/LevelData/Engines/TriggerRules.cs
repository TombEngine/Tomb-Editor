#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Engines;

/// <summary>What the triggers of an engine can be: the lists of the trigger window, and which values of a trigger the game reads.</summary>
/// <remarks>The numbers and names of the flip effects, actions and conditions are in the catalog of the extended trigger set (<c>NgCatalog.xml</c>), and those of a plugin in its own file.</remarks>
public sealed record TriggerRules
{
    /// <summary>The types of the old engines, in the order they are offered. An engine puts its own after them; TR1 has all but the antitrigger.</summary>
    public static IReadOnlyList<TriggerType> ClassicTypes { get; } =
    [
        TriggerType.Trigger,
        TriggerType.Pad,
        TriggerType.Switch,
        TriggerType.Key,
        TriggerType.Pickup,
        TriggerType.Heavy,
        TriggerType.Antipad,
        TriggerType.Combat,
        TriggerType.Dummy,
        TriggerType.Antitrigger
    ];

    /// <summary>The target types of the old engines, in the order they are offered. An engine puts its own after them; TR5 has all but the secret.</summary>
    public static IReadOnlyList<TriggerTargetType> ClassicTargetTypes { get; } =
    [
        TriggerTargetType.Object,
        TriggerTargetType.Camera,
        TriggerTargetType.Sink,
        TriggerTargetType.FlipMap,
        TriggerTargetType.FlipOn,
        TriggerTargetType.FlipOff,
        TriggerTargetType.Target,
        TriggerTargetType.FinishLevel,
        TriggerTargetType.PlayAudio,
        TriggerTargetType.FlipEffect,
        TriggerTargetType.Secret
    ];

    /// <summary>Gets the types that a trigger can have, in the order they are offered.</summary>
    public required IReadOnlyList<TriggerType> Types { get; init; }

    /// <summary>
    /// Gets the types that the editor does not offer, because the engine takes them as another one, but that the compiler still writes, with a warning
    /// (<see cref="TombLib.LevelData.Triggers.TriggerMisreads"/>). A type that is in neither list is left out of the level.
    /// </summary>
    public IReadOnlyList<TriggerType> MisreadTypes { get; init; } = [];

    /// <summary>
    /// Gets the target types that a trigger can have, in the order they are offered. <see cref="TriggerTargetType.FlyByCamera"/> also depends on the level (<see cref="CameraRules.HasFlybys"/>),
    /// and a trigger of the type <see cref="TriggerType.ConditionNg"/> has a target type of its own.
    /// </summary>
    public required IReadOnlyList<TriggerTargetType> TargetTypes { get; init; }

    /// <summary>
    /// Gets the target types that the editor does not offer, because the engine does nothing with them, but that the compiler still writes, with a warning
    /// (<see cref="TombLib.LevelData.Triggers.TriggerMisreads"/>). A target type that is in neither list is left out of the level.
    /// </summary>
    public IReadOnlyList<TriggerTargetType> IgnoredTargetTypes { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether the engine always goes to the next level, whatever number a trigger that finishes the level has. The editor offers no other number then. TR3
    /// ignores the number too, but there the editor still offers any.
    /// </summary>
    public required bool FinishesToNextLevelOnly { get; init; }

    /// <summary>Gets a value indicating whether the program has the file names of the levels and their order in itself. Otherwise they are in a script.</summary>
    public bool HasFixedLevelOrder { get; init; }

    /// <summary>
    /// Gets the highest flip map that a trigger can name, or <see langword="null"/> for any number. The editor offers no higher one; a trigger that has one keeps it, and the compiler writes it with a
    /// warning. In the engines where all rooms flip together, each number still has its own code bits.
    /// </summary>
    public required int? MaxFlipMap { get; init; }

    /// <summary>
    /// Gets a value indicating whether the target types <see cref="TriggerTargetType.FlipOn"/> and <see cref="TriggerTargetType.FlipOff"/> do nothing before the flip map has all five code bits. TR5 does not
    /// look at the bits there (<c>TestTriggers</c>).
    /// </summary>
    public required bool FlipOnNeedsCodeBits { get; init; }

    /// <summary>Gets which flip effects a trigger can name.</summary>
    public required FlipEffectSet FlipEffects { get; init; }

    /// <summary>Gets the flip effects that turn a flip map, beside the target types that do.</summary>
    public IReadOnlyList<int> FlippingEffects { get; init; } = [];

    /// <summary>Gets the slots of the objects that turn a flip map by themselves, where the name of their slot in Tomb Engine does not tell it.</summary>
    public IReadOnlyList<uint> FlippingSlots { get; init; } = [];

    /// <summary>Gets the slots of the objects that carry or throw Lara to a higher place, where the name of their slot in Tomb Engine does not tell it.</summary>
    public IReadOnlyList<uint> CarryingSlots { get; init; } = [];

    /// <summary>
    /// Gets the flip effects that the game can run from a trigger and that end by themselves, or <see langword="null"/> where none is known to do harm. The compiler writes a trigger with another one, with a warning
    /// (<see cref="TombLib.LevelData.Triggers.TriggerMisreads"/>).
    /// </summary>
    public IReadOnlyList<ushort>? HarmlessFlipEffects { get; init; }

    /// <summary>
    /// Gets a value indicating whether a flip effect starts only when the triggers of its sector have flipped the rooms (<see cref="TombLib.LevelData.Triggers.LoneFlipEffect"/>).
    /// </summary>
    public bool NeedsFlipForEffects { get; init; }

    /// <summary>Gets a value indicating whether the game is known not to read the timer of a trigger with a flip effect.</summary>
    public bool IgnoresTimerOfEffects { get; init; }

    /// <summary>Gets a value indicating whether the flip effect 2 plays the sound of a flood, so that a level with such a trigger needs the sound.</summary>
    public required bool HasFloodSound { get; init; }

    /// <summary>
    /// Gets a value indicating whether a pickup trigger notices only an item whose OCB has the bit 64 (and not the bit 128). Otherwise it notices every item that was taken.
    /// </summary>
    public required bool NeedsOcbForPickup { get; init; }

    /// <summary>Gets a value indicating whether a flip effect, an action or a condition can come from a plugin.</summary>
    public required bool HasPlugins { get; init; }

    /// <summary>Gets a value indicating whether a flip effect, an action or a condition can have an extra value beside its target and its timer.</summary>
    public required bool HasExtraValue { get; init; }

    /// <summary>Gets a value indicating whether a trigger can be written as a line of the script or as a command of an animation.</summary>
    public required bool HasScriptText { get; init; }

    /// <summary>
    /// Gets a value indicating whether a flip effect, an action or a condition keeps its timer as a value of its own. Otherwise the timer of the sector is its timer.
    /// </summary>
    public required bool KeepsTimerOfEffects { get; init; }

    /// <summary>
    /// Gets a value indicating whether the game is known to read the byte that a sector has for its timer with a sign, so that a timer goes from -128 to 127 and not from 0 to 255. It is not known for TR1
    /// and TR2. The timer of a camera has no sign in any engine.
    /// </summary>
    public required bool HasSignedTimer { get; init; }

    /// <summary>Gets a value indicating whether a trigger that finishes the level has a timer, which is the start position of the next level.</summary>
    public required bool HasFinishTimer { get; init; }

    /// <summary>Gets a value indicating whether the one-shot flag counts for a flip effect or an action.</summary>
    public required bool HasOneShotEffects { get; init; }

    /// <summary>Gets a value indicating whether the one-shot flag counts for a trigger that plays an audio track.</summary>
    public required bool HasOneShotAudio { get; init; }
}
