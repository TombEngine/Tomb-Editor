#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Engines;

/// <summary>
/// The moveables of an engine that do nothing until something sets them off: a trigger, a script or their own activation code bits, all of them set. An engine runs the control routine of an
/// object only while the object is active, and a level starts with every object at rest whose bits are not all set.
/// </summary>
public sealed record SleepingMoveables
{
    /// <summary>Gets the slots that are of no use while they sleep: enemies, emitters, lights, and traps that are hidden until they work.</summary>
    public required IReadOnlySet<uint> Idle { get; init; }

    /// <summary>Gets the slots that stand still where they were placed while they sleep, so they can serve as decoration: traps with a model, fans and statues that come to life.</summary>
    public required IReadOnlySet<uint> Still { get; init; }

    /// <summary>Gets the objects that set off a sleeping moveable without a trigger, by the slot of the moveable that they wake.</summary>
    public required IReadOnlyDictionary<uint, IReadOnlyList<MoveableWaker>> WokenBy { get; init; }
}

/// <summary>An object that sets off other moveables of a level by itself.</summary>
/// <param name="Slot">The slot of the object.</param>
/// <param name="LeastOcb">The least OCB with which it does so; the default is every OCB.</param>
public readonly record struct MoveableWaker(uint Slot, short LeastOcb = short.MinValue);
