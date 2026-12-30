#nullable enable

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TombEditor.Triggers;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;

namespace TombEditor;

/// <summary>
/// The state of everything the event set editor and <see cref="EventSetDeletion"/> can change: the global
/// and volume event sets (instances, order and contents), the collapsed folders and the event set of every volume.
/// <see cref="Restore"/> writes the values back into the same <see cref="EventSet"/> instances and into the live lists,
/// so other undo steps and volumes that hold these instances stay valid.
/// </summary>
public sealed class EventSetsSnapshot
{
    private sealed record SetState(EventSet Instance, EventSet Content, string Description);

    private sealed record VolumeState(VolumeInstance Volume, EventSet? EventSet, bool Enabled, bool DetectInAdjacentRooms);

    private readonly List<SetState> _globalSets;
    private readonly List<SetState> _volumeSets;
    private readonly HashSet<string> _collapsedGlobalFolders;
    private readonly HashSet<string> _collapsedVolumeFolders;
    private readonly List<VolumeState> _volumes;

    private EventSetsSnapshot(List<SetState> globalSets, List<SetState> volumeSets, EventSetsSnapshot view, List<VolumeState> volumes)
    {
        (_globalSets, _volumeSets, _volumes) = (globalSets, volumeSets, volumes);
        (_collapsedGlobalFolders, _collapsedVolumeFolders) = (view._collapsedGlobalFolders, view._collapsedVolumeFolders);
    }

    private EventSetsSnapshot(LevelSettings settings, IEnumerable<VolumeInstance> volumes)
    {
        _globalSets = CaptureSets(settings.GlobalEventSets);
        _volumeSets = CaptureSets(settings.VolumeEventSets);
        _collapsedGlobalFolders = [.. settings.CollapsedGlobalEventSetFolders];
        _collapsedVolumeFolders = [.. settings.CollapsedVolumeEventSetFolders];
        _volumes = [.. volumes.Select(volume => new VolumeState(volume, volume.EventSet, volume.Enabled, volume.DetectInAdjacentRooms))];
    }

    /// <summary>
    /// Captures the current event set state of a level. The contents of the event sets are deep copies.
    /// </summary>
    public static EventSetsSnapshot Capture(Level level)
        => new(level.Settings, level.GetAllObjects().OfType<VolumeInstance>());

    /// <summary>
    /// Describes this state with other event sets, which <see cref="Restore"/> then gives to the level. The volumes whose event set is not among them have none.
    /// </summary>
    /// <param name="globalSets">The global event sets in their order, each with the content that it gets.</param>
    /// <param name="volumeSets">The volume event sets in their order, each with the content that it gets.</param>
    /// <returns>The other state.</returns>
    public EventSetsSnapshot With(IEnumerable<(EventSet Instance, EventSet Content)> globalSets, IEnumerable<(EventSet Instance, EventSet Content)> volumeSets)
    {
        List<SetState> volumes = Describe(volumeSets);
        HashSet<EventSet> gone = new(_volumeSets.Select(static state => state.Instance).Where(set => !volumes.Exists(state => ReferenceEquals(state.Instance, set))), ReferenceEqualityComparer.Instance);

        return new EventSetsSnapshot(Describe(globalSets), volumes, this, [.. _volumes.Select(state => state.EventSet is { } set && gone.Contains(set) ? state with { EventSet = null } : state)]);
    }

    /// <summary>Tells whether two lists of event sets are the same: the same instances in the same order with equal contents.</summary>
    /// <param name="first">The first list, each set with the content that counts.</param>
    /// <param name="second">The second list.</param>
    /// <returns><see langword="true"/> when nothing differs.</returns>
    public static bool AreSame(IEnumerable<(EventSet Instance, EventSet Content)> first, IEnumerable<(EventSet Instance, EventSet Content)> second)
        => SetsAreSame(Describe(first), Describe(second));

    /// <summary>
    /// Returns whether another snapshot describes the same state: the same instances in the same order with equal contents, and the same
    /// event set, enabled state and adjacent room detection per volume. The collapsed folders, the last used event of a set and the pan
    /// position of an event are view state of the editor. A restore brings them back, but they do not count as a change.
    /// </summary>
    public bool IsSameAs(EventSetsSnapshot other)
    {
        return SetsAreSame(_globalSets, other._globalSets) &&
               SetsAreSame(_volumeSets, other._volumeSets) &&
               VolumesAreSame(other);
    }

    /// <summary>
    /// Writes the captured state back into a level and returns the volumes whose values changed by that.
    /// The live lists keep their identity, and every captured <see cref="EventSet"/> instance gets its captured values.
    /// A volume that was not part of the snapshot loses its event set if the restored list no longer contains it.
    /// </summary>
    public List<VolumeInstance> Restore(Level level)
    {
        RestoreGlobal(level);

        return RestoreVolumes(level);
    }

    /// <summary>Writes only the global event sets and their folders back: what an editor of the global event sets can change.</summary>
    public void RestoreGlobal(Level level)
    {
        RestoreSets(level.Settings.GlobalEventSets, _globalSets);
        RestoreFolders(level.Settings.CollapsedGlobalEventSetFolders, _collapsedGlobalFolders);
    }

    /// <summary>
    /// Writes only the volume event sets, their folders and the values of the volumes back, and returns the volumes whose values changed by
    /// that: what an editor of the volume event sets can change.
    /// </summary>
    public List<VolumeInstance> RestoreVolumes(Level level)
    {
        var settings = level.Settings;

        RestoreSets(settings.VolumeEventSets, _volumeSets);
        RestoreFolders(settings.CollapsedVolumeEventSetFolders, _collapsedVolumeFolders);

        var changed = new List<VolumeInstance>();
        var captured = new HashSet<VolumeInstance>(_volumes.Select(state => state.Volume), ReferenceEqualityComparer.Instance);

        foreach (var state in _volumes)
        {
            if (RestoreVolume(state))
                changed.Add(state.Volume);
        }

        foreach (var volume in level.GetAllObjects().OfType<VolumeInstance>())
        {
            if (captured.Contains(volume) || volume.EventSet is null || ContainsInstance(settings.VolumeEventSets, volume.EventSet))
                continue;

            volume.EventSet = null;
            changed.Add(volume);
        }

        return changed;
    }

    private static List<SetState> CaptureSets(List<EventSet> sets)
        => [.. sets.Select(set => new SetState(set, set.Clone(), Describe(set)))];

    private static List<SetState> Describe(IEnumerable<(EventSet Instance, EventSet Content)> sets)
        => [.. sets.Select(static set => new SetState(set.Instance, set.Content, Describe(set.Content)))];

    private static bool ContainsInstance(List<EventSet> sets, EventSet set)
        => sets.Any(item => ReferenceEquals(item, set));

    private static bool SetsAreSame(List<SetState> first, List<SetState> second)
        => first.Count == second.Count &&
           first.Zip(second).All(pair => ReferenceEquals(pair.First.Instance, pair.Second.Instance) && pair.First.Description == pair.Second.Description);

    private bool VolumesAreSame(EventSetsSnapshot other)
    {
        if (_volumes.Count != other._volumes.Count)
            return false;

        var otherStates = other._volumes.ToDictionary(state => state.Volume, ReferenceEqualityComparer.Instance);

        return _volumes.All(state => otherStates.TryGetValue(state.Volume, out var otherState) &&
                                     ReferenceEquals(state.EventSet, otherState.EventSet) &&
                                     state.Enabled == otherState.Enabled &&
                                     state.DetectInAdjacentRooms == otherState.DetectInAdjacentRooms);
    }

    private static void RestoreSets(List<EventSet> liveList, List<SetState> states)
    {
        liveList.Clear();

        foreach (var state in states)
        {
            CopyContent(state.Content, state.Instance);
            liveList.Add(state.Instance);
        }
    }

    private static void RestoreFolders(HashSet<string> liveFolders, HashSet<string> folders)
    {
        liveFolders.Clear();
        liveFolders.UnionWith(folders);
    }

    private static bool RestoreVolume(VolumeState state)
    {
        var volume = state.Volume;

        bool changed = !ReferenceEquals(volume.EventSet, state.EventSet) ||
                       volume.Enabled != state.Enabled ||
                       volume.DetectInAdjacentRooms != state.DetectInAdjacentRooms;

        volume.EventSet = state.EventSet;
        volume.Enabled = state.Enabled;
        volume.DetectInAdjacentRooms = state.DetectInAdjacentRooms;

        return changed;
    }

    private static void CopyContent(EventSet source, EventSet target)
    {
        // Copy again, so that the snapshot never shares nodes or events with the live state.
        var content = source.Clone();

        target.Name = content.Name;
        target.Folder = content.Folder;
        target.LastUsedEvent = content.LastUsedEvent;

        if (target is VolumeEventSet targetVolumeSet && content is VolumeEventSet contentVolumeSet)
            targetVolumeSet.Activators = contentVolumeSet.Activators;

        foreach (var type in target.Events.Keys.Where(type => !content.Events.ContainsKey(type)).ToList())
            target.Events.Remove(type);

        foreach (var (type, contentEvent) in content.Events)
        {
            if (target.Events.TryGetValue(type, out var targetEvent))
                CopyEvent(contentEvent, targetEvent);
            else
                target.Events.Add(type, contentEvent);
        }
    }

    private static void CopyEvent(Event source, Event target)
    {
        target.Mode = source.Mode;
        target.Function = source.Function;
        target.Argument = source.Argument;
        target.NodePosition = source.NodePosition;
        target.CallCounter = source.CallCounter;
        target.Enabled = source.Enabled;
        target.Nodes.Clear();
        target.Nodes.AddRange(source.Nodes);
    }

    // The equality of Event and EventSet compares only some fields and nodes by hash, which is too weak to decide
    // that nothing changed. This text covers every field instead, except the view state (last used event, pan position).
    private static string Describe(EventSet set)
    {
        var text = new StringBuilder();

        AppendValue(text, set.GetType().Name);
        AppendValue(text, set.Name);
        AppendValue(text, set.Folder);

        if (set is VolumeEventSet volumeSet)
            AppendValue(text, ((int)volumeSet.Activators).ToString(CultureInfo.InvariantCulture));

        foreach (var (type, evt) in set.Events.OrderBy(pair => pair.Key))
        {
            AppendValue(text, type.ToString());
            AppendValue(text, evt.Mode.ToString());
            AppendValue(text, evt.Function);
            AppendValue(text, evt.Argument);
            AppendValue(text, evt.CallCounter.ToString(CultureInfo.InvariantCulture));
            AppendValue(text, evt.Enabled.ToString());
            AppendValue(text, evt.Nodes.Count.ToString(CultureInfo.InvariantCulture));

            foreach (var node in evt.Nodes)
                AppendNode(text, node);
        }

        return text.ToString();
    }

    private static void AppendNode(StringBuilder text, TriggerNode? node)
    {
        if (node is null)
        {
            text.Append("(none)");
            return;
        }

        text.Append('{');
        AppendValue(text, node.GetType().Name);
        AppendValue(text, node.Name);
        AppendValue(text, node.Size.ToString(CultureInfo.InvariantCulture));
        AppendValue(text, node.Color.ToString("R", CultureInfo.InvariantCulture));
        AppendValue(text, node.Locked.ToString());
        AppendValue(text, node.Function);
        AppendValue(text, node.ScreenPosition.ToString("R", CultureInfo.InvariantCulture));
        AppendValue(text, node.Arguments.Count.ToString(CultureInfo.InvariantCulture));

        foreach (var argument in node.Arguments)
        {
            AppendValue(text, argument.Name);
            AppendValue(text, argument.Value);
        }

        if (node is TriggerNodeCondition condition)
            AppendNode(text, condition.Else);

        AppendNode(text, node.Next);
        text.Append('}');
    }

    // Length-prefixed, so that no value can mimic a separator.
    private static void AppendValue(StringBuilder text, string? value)
    {
        value ??= string.Empty;
        text.Append(value.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(value).Append(';');
    }
}
