#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.NG;

namespace TombLib.LevelData.Triggers;

/// <summary>
/// The triggers of one sector as the game gets them: those that the engine of the level has, with the trigger first that sets up the sector.
/// </summary>
/// <remarks>
/// A sector of the level file has one trigger type, one timer, one one-shot flag and one set of code bits, all of them those of the setup trigger. The other triggers of the sector only add
/// their action; a camera, a flyby camera and an event store values of their own with it. The compilers and the level checks read the triggers of a sector through this class, so they agree
/// about which trigger decides.
/// </remarks>
public sealed class SectorTriggerChain
{
    private SectorTriggerChain(IReadOnlyList<TriggerInstance> triggers)
        => Triggers = triggers;

    /// <summary>Gets the triggers in the order of the level file, the setup trigger first; empty when the engine has none of them.</summary>
    public IReadOnlyList<TriggerInstance> Triggers { get; }

    /// <summary>Gets the trigger whose type, timer, one-shot flag and code bits hold for the whole sector, or <see langword="null"/> without triggers.</summary>
    public TriggerInstance? Setup
        => Triggers.Count > 0 ? Triggers[0] : null;

    /// <summary>Gets a value indicating whether the sector waits for the object that its setup trigger names: a switch, a key hole or a pickup.</summary>
    public bool WaitsForObject
        => Setup is { TriggerType: TriggerType.Switch or TriggerType.Key or TriggerType.Pickup };

    /// <summary>Gets the triggers whose action runs when the sector is set off: all of them, or all but the setup trigger when that one only names the object that the sector waits for.</summary>
    public IEnumerable<TriggerInstance> Actions
        => WaitsForObject ? Triggers.Skip(1) : Triggers;

    /// <summary>Gets the triggers of a sector as the game gets them.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="sector">The sector.</param>
    /// <returns>The triggers.</returns>
    public static SectorTriggerChain Of(LevelSettings settings, Sector sector)
    {
        List<TriggerInstance> triggers = [.. sector.Triggers.Where(trigger => NgParameterInfo.TriggerIsValid(settings, trigger))];

        if (triggers.Count > 1)
            TriggerInstance.SortTriggerList(ref triggers);

        return new SectorTriggerChain(triggers);
    }

    /// <summary>
    /// Tells whether a sector has the code bits of its setup trigger. All sectors have them but those of a TRNG condition with an extra value: it lies in the place of the bits, and the engine
    /// sets all five of them when it has read it. A condition without an extra value leaves the place alone, so without the bits nothing in its sector that waits for all five would start.
    /// </summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="setup">The setup trigger of the sector.</param>
    /// <returns><see langword="false"/> for a condition that has an extra value.</returns>
    public static bool HasCodeBits(LevelSettings settings, TriggerInstance setup)
        => setup.TriggerType != TriggerType.ConditionNg || NgParameterInfo.GetExtraRange(settings, setup.TriggerType, setup.TargetType, setup.Target, setup.Timer, setup.Plugin, out _).IsEmpty;
}
