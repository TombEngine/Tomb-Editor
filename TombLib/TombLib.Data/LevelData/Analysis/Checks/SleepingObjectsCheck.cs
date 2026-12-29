#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Playability;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Triggers;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks for objects that do nothing in the game because nothing sets them off: enemies, emitters, lights and hidden traps (a warning), and traps and statues that only stand there (information).
/// </summary>
/// <remarks>
/// Which moveables sleep is a rule of the engine (<see cref="ObjectRules.SleepingMoveables"/>). A trigger of any kind that acts on the object counts, whether Lara or something heavy sets it off, and so do all five
/// activation code bits of the object, a script or an event set that names it, and an object of the level that wakes it. An antitrigger does not count, nor does the first target of a switch, a key hole or a pickup,
/// which the sector waits for.
/// </remarks>
public sealed class SleepingObjectsCheck : ILevelCheck
{
    private static readonly FindingFormat s_idle = new("Sleeping.Idle", "The moveable {0} sleeps until something sets it off, and nothing does, so it does nothing in the game. {1}");
    private static readonly FindingFormat s_idleOrScript = new("Sleeping.IdleOrScript", "The moveable {0} sleeps until something sets it off, and nothing does, so it does nothing in the game, unless the script of the level sets it off. {1}") { Kind = "Sleeping.Idle" };
    private static readonly FindingFormat s_still = new("Sleeping.Still", "The moveable {0} sleeps until something sets it off, and nothing does, so it stands still in the game. {1}");
    private static readonly FindingFormat s_stillOrScript = new("Sleeping.StillOrScript", "The moveable {0} sleeps until something sets it off, and nothing does, so it stands still in the game, unless the script of the level sets it off. {1}") { Kind = "Sleeping.Still" };
    private static readonly FindingFormat s_setOff = new("Sleeping.SetOff", "Add a trigger that names the object, or set all five activation code bits of the object, which set it off when the level starts.");

    /// <summary>The id of the check.</summary>
    public const string CheckId = "sleeping";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name { get; } = new FindingFormat("Sleeping.Name", "Objects that nothing sets off");

    /// <inheritdoc />
    public FindingText Description { get; } = new FindingFormat("Sleeping.Description",
        "Looks for objects that wait for a trigger, such as enemies, traps, emitters and lights, and that no trigger names. It does not look at doors.");

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        SleepingMoveables rules = level.Settings.Engine.Objects.SleepingMoveables;
        MoveableInstance[] moveables = [.. level.ExistingRooms.SelectMany(static room => room.Objects).OfType<MoveableInstance>()];

        MoveableInstance[] sleepers = [.. moveables.Where(moveable => moveable.CodeBits != ObjectRules.MaxCodeBits
            && (rules.Idle.Contains(moveable.WadObjectId.TypeId) || rules.Still.Contains(moveable.WadObjectId.TypeId))
            && !IsWoken(moveable, moveables, rules))];

        if (sleepers.Length == 0)
            return [];

        HashSet<ObjectInstance> triggered = TriggeredObjects(level);
        var names = new ScriptedNames(level.Settings);

        return sleepers
            .Where(moveable => !triggered.Contains(moveable) && !IsNamed(moveable, names, level.Settings))
            .GroupBy(static moveable => (moveable.Room, moveable.WadObjectId.TypeId))
            .Select(kind => Finding(level.Settings, [.. kind], rules.Idle.Contains(kind.Key.TypeId)));
    }

    private static bool IsWoken(MoveableInstance moveable, IReadOnlyList<MoveableInstance> moveables, SleepingMoveables rules)
    {
        return rules.WokenBy.TryGetValue(moveable.WadObjectId.TypeId, out IReadOnlyList<MoveableWaker>? wakers)
            && moveables.Any(other => other != moveable && wakers.Any(waker => waker.Slot == other.WadObjectId.TypeId && other.Ocb >= waker.LeastOcb));
    }

    private static bool IsNamed(MoveableInstance moveable, ScriptedNames names, LevelSettings settings)
        => names.PlaceOf(moveable.LuaName) is not null || names.PlaceOfSlot(PlayRoles.SlotName(settings.GameVersion, moveable.WadObjectId.TypeId)) is not null;

    private static HashSet<ObjectInstance> TriggeredObjects(Level level)
    {
        var triggered = new HashSet<ObjectInstance>();

        foreach (Room room in level.ExistingRooms)
        {
            foreach (Sector sector in room.Sectors)
            {
                if (sector.Triggers.Count == 0)
                    continue;

                SectorTriggerChain chain = SectorTriggerChain.Of(level.Settings, sector);

                if (chain.Setup is null or { TriggerType: TriggerType.Antitrigger or TriggerType.Antipad or TriggerType.HeavyAntitrigger or TriggerType.Dummy })
                    continue;

                // An action of TRNG can name its object in any of its values.
                foreach (TriggerInstance trigger in chain.Actions)
                    triggered.UnionWith(new[] { trigger.Target, trigger.Timer, trigger.Extra, trigger.Plugin }.OfType<ObjectInstance>());
            }
        }

        return triggered;
    }

    private static LevelFinding Finding(LevelSettings settings, IReadOnlyList<MoveableInstance> objects, bool idle)
    {
        // Nothing here reads the scripts of TRNG, which can set off an object by its ID.
        FindingFormat format = (idle, settings.Engine.Objects.HasScriptIds) switch
        {
            (true, false) => s_idle,
            (true, true) => s_idleOrScript,
            (false, false) => s_still,
            _ => s_stillOrScript
        };

        return new LevelFinding(CheckId, idle ? LevelFindingSeverity.Warning : LevelFindingSeverity.Information, objects[0].Room, objects[0].SectorPosition,
            format.With(objects[0].ItemType, PlacedObjects.Describe(objects)), s_setOff) { Object = objects[0], Places = PlacedObjects.Places(objects) };
    }
}
