#nullable enable

using System.Collections.Generic;
using System.Linq;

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
        List<TriggerInstance> triggers = [.. sector.Triggers.Where(trigger => TriggerSlots.IsValid(settings, trigger))];

        if (triggers.Count > 1)
            TriggerInstance.SortTriggerList(ref triggers);

        return new SectorTriggerChain(triggers);
    }
}
