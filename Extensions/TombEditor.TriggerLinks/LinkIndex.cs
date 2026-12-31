using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;

namespace TombEditor.TriggerLinks;

/// <summary>
/// A trigger or a volume and an object that it acts on.
/// </summary>
/// <param name="From">The trigger or the volume.</param>
/// <param name="To">The object.</param>
internal readonly record struct TriggerLink(ObjectId From, ObjectId To);

/// <summary>
/// All links of a level.
/// </summary>
/// <remarks>
/// A trigger acts on every object that its target, its timer or its extra value names. A trigger of a flyby camera starts the whole sequence, so its link ends at the first camera, wherever in the
/// sequence the camera is that it names. A volume of TombEngine, and a trigger that runs an event, act on the objects that the nodes of their events name (<see cref="EventObjects"/>). What has no place in the level, such as a
/// flip map, a room, a sound or a number, has no link.
/// </remarks>
internal sealed class LinkIndex
{
    // The number of an event in a trigger is its place here (LevelTrigger.Timer).
    private static readonly string[] s_events =
        ["OnVolumeEnter", "OnVolumeInside", "OnVolumeLeave", "OnLoop", "OnLoadGame", "OnSaveGame", "OnLevelStart", "OnLevelEnd", "OnUseItem", "OnFreeze", "OnPickup", "OnVehicleEnter", "OnVehicleLeave"];

    private readonly Dictionary<ObjectId, List<TriggerLink>> _from = [];
    private readonly Dictionary<ObjectId, List<TriggerLink>> _to = [];

    private LinkIndex()
    { }

    /// <summary>Gets the links of a level without any.</summary>
    public static LinkIndex Empty { get; } = new();

    /// <summary>
    /// Finds the links of a level.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="functions">The functions that the nodes of its events can have.</param>
    /// <returns>The links.</returns>
    public static LinkIndex Create(LevelCopy level, IReadOnlyList<NodeFunctionInfo> functions)
    {
        var index = new LinkIndex();
        var events = new EventObjects(level.Objects.Values, functions);
        ILookup<int?, LevelObject> sequences = level.Objects.Values.Where(static instance => instance.Settings is FlybyCameraSettings)
            .OrderBy(static camera => ((FlybyCameraSettings)camera.Settings!).Number)
            .ToLookup(static camera => ((FlybyCameraSettings)camera.Settings!).Sequence);

        foreach (LevelObject source in level.Objects.Values)
        {
            if (source.Trigger is { } trigger)
                index.AddTrigger(source.Id, trigger, level, events, sequences);
            else if (source.Settings is VolumeSettings { EventSet: { } name } && FindSet(level, EventSetKind.Volume, name) is { } set)
            {
                foreach (ObjectId target in set.Events.SelectMany(events.Find))
                    index.Add(source.Id, target);
            }
        }

        return index;
    }

    /// <summary>
    /// Gets the links that begin at a trigger or a volume.
    /// </summary>
    /// <param name="source">The trigger or the volume.</param>
    /// <returns>The links, each of them once.</returns>
    public IReadOnlyList<TriggerLink> GetFrom(ObjectId source)
        => _from.TryGetValue(source, out List<TriggerLink>? links) ? links : [];

    /// <summary>
    /// Gets the links that concern an object: those that end at it, and for a flyby camera those of its sequence.
    /// </summary>
    /// <param name="target">The object.</param>
    /// <returns>The links, each of them once.</returns>
    public IReadOnlyList<TriggerLink> GetTo(ObjectId target)
        => _to.TryGetValue(target, out List<TriggerLink>? links) ? links : [];

    // The first one of a name counts, as in the editor.
    private static LevelEventSet? FindSet(LevelCopy level, EventSetKind kind, string name)
        => level.EventSets.FirstOrDefault(set => set.Kind == kind && set.Name == name);

    private void AddTrigger(ObjectId id, LevelTrigger trigger, LevelCopy level, EventObjects events, ILookup<int?, LevelObject> sequences)
    {
        foreach (TriggerValue? value in new[] { trigger.Target, trigger.Timer, trigger.Extra })
        {
            if (value?.Object is not { } named || !level.Objects.TryGetValue(named, out LevelObject? target))
                continue;

            if (trigger.TargetType == LevelTriggerTargetType.FlybyCamera && target.Settings is FlybyCameraSettings { Sequence: var sequence })
                AddSequence(id, [.. sequences[sequence]]);
            else
                Add(id, named);
        }

        if (GetEventKind(trigger) is { } kind && trigger is { Target.Text: { } name, Timer.Number: { } number } && number >= 0 && number < s_events.Length && FindSet(level, kind, name) is { } set)
        {
            foreach (ObjectId target in set.Events.Where(levelEvent => levelEvent.Type == s_events[number]).SelectMany(events.Find))
                Add(id, target);
        }
    }

    private static EventSetKind? GetEventKind(LevelTrigger trigger) => trigger.TargetType switch
    {
        LevelTriggerTargetType.VolumeEvent => EventSetKind.Volume,
        LevelTriggerTargetType.GlobalEvent => EventSetKind.Global,
        _ => null
    };

    private void AddSequence(ObjectId trigger, IReadOnlyList<LevelObject> cameras)
    {
        var link = new TriggerLink(trigger, cameras[0].Id);

        Add(_from, trigger, link);

        foreach (LevelObject camera in cameras)
            Add(_to, camera.Id, link);
    }

    private void Add(ObjectId source, ObjectId target)
    {
        // The nodes of a volume can name the volume itself.
        if (source == target)
            return;

        var link = new TriggerLink(source, target);

        Add(_from, source, link);
        Add(_to, target, link);
    }

    private static void Add(Dictionary<ObjectId, List<TriggerLink>> lists, ObjectId key, TriggerLink link)
    {
        if (!lists.TryGetValue(key, out List<TriggerLink>? links))
            lists.Add(key, links = []);

        if (!links.Contains(link))
            links.Add(link);
    }
}
