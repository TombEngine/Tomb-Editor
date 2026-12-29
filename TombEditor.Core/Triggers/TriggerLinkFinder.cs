using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Rendering;
using TombLib.LevelData;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.Triggers;

/// <summary>
/// Finds the links of the selected objects: from a trigger to what it acts on, and from every trigger that acts on an object to that object. A volume of Tomb Engine is a trigger too: it acts on
/// the objects that the nodes of its event set name.
/// </summary>
/// <remarks>
/// A trigger acts on every object that its target, its timer or its extra value names. A trigger of a flyby camera starts the whole sequence, so its link ends at the first camera, wherever in the
/// sequence the camera is that it names. What has no place in the level, such as a flip map, a room, a sound or a number, has no link.
/// </remarks>
public sealed class TriggerLinkFinder
{
    // The start is a little above the floor, so the floor does not hide it.
    private const float StartHeight = 32.0f;

    private readonly Level _level;
    private readonly EventSetObjects _events;
    private readonly HashSet<ObjectInstance> _selected = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<int> _selectedSequences = [];
    private readonly Dictionary<int, FlybyCameraInstance> _firstCameras = [];

    private readonly HashSet<TriggerLink> _known = [];
    private readonly List<TriggerLink> _links = [];

    private TriggerLinkFinder(Level level)
        => (_level, _events) = (level, new EventSetObjects(level));

    /// <summary>Finds the links of the selected objects.</summary>
    /// <param name="level">The level.</param>
    /// <param name="selection">What is selected. A group stands for its objects.</param>
    /// <returns>The links, each of them once, also when several triggers of the same sectors act on the same object.</returns>
    public static IReadOnlyList<TriggerLink> Find(Level level, IReadOnlyList<ObjectInstance> selection)
        => new TriggerLinkFinder(level).Find(selection);

    private IReadOnlyList<TriggerLink> Find(IReadOnlyList<ObjectInstance> selection)
    {
        foreach (ObjectInstance instance in selection)
        {
            if (instance is ObjectGroup group)
                _selected.UnionWith(group);
            else
                _selected.Add(instance);
        }

        foreach (ObjectInstance instance in _selected)
        {
            if (instance is TriggerInstance trigger)
                AddLinksOf(trigger, onlyToSelected: false);
            else if (instance is VolumeInstance volume)
                AddLinksOf(volume, onlyToSelected: false);

            if (instance is FlybyCameraInstance camera)
                _selectedSequences.Add(camera.Sequence);
        }

        // Nothing leads to a light, for example, so the rooms are not searched for it. A volume is no target of a trigger, but the nodes of an event can name it.
        if (_selected.Any(static instance => Level.IsTriggerTarget(instance) || instance is VolumeInstance))
            AddLinksToSelected();

        return _links;
    }

    private void AddLinksToSelected()
    {
        foreach (Room room in _level.ExistingRooms)
        {
            AddLinksToSelected(room);

            foreach (PositionBasedObjectInstance instance in room.Objects)
            {
                if (instance is VolumeInstance volume)
                    AddLinksOf(volume, onlyToSelected: true);
            }
        }
    }

    // This runs in each step of a drag, so it does not collect the triggers of the room in a set first: each trigger is taken at the first sector of its area.
    private void AddLinksToSelected(Room room)
    {
        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                foreach (TriggerInstance trigger in room.Sectors[x, z].Triggers)
                {
                    if (trigger.Area.X0 == x && trigger.Area.Y0 == z)
                        AddLinksOf(trigger, onlyToSelected: true);
                }
            }
        }
    }

    private void AddLinksOf(TriggerInstance trigger, bool onlyToSelected)
    {
        if (trigger.Room is null)
            return;

        AddLink(trigger, trigger.Target, onlyToSelected);
        AddLink(trigger, trigger.Timer, onlyToSelected);
        AddLink(trigger, trigger.Extra, onlyToSelected);

        if (trigger.TargetType is not (TriggerTargetType.VolumeEvent or TriggerTargetType.GlobalEvent))
            return;

        foreach (PositionBasedObjectInstance instance in _events.Of(trigger))
            AddLink(trigger, instance, onlyToSelected);
    }

    private void AddLinksOf(VolumeInstance volume, bool onlyToSelected)
    {
        if (volume is not { Room: not null, EventSet: { } events })
            return;

        foreach (Event levelEvent in events.Events.Values)
        {
            foreach (PositionBasedObjectInstance instance in _events.Of(levelEvent))
                AddLink(volume, instance, onlyToSelected);
        }
    }

    private void AddLink(ObjectInstance source, ITriggerParameter? parameter, bool onlyToSelected)
    {
        if (parameter is not PositionBasedObjectInstance { Room: not null } target || ReferenceEquals(target, source))
            return;

        bool startsSequence = target is FlybyCameraInstance && source is TriggerInstance { TargetType: TriggerTargetType.FlyByCamera };

        if (onlyToSelected && !_selected.Contains(target) && !(startsSequence && _selectedSequences.Contains(((FlybyCameraInstance)target).Sequence)))
            return;

        if (startsSequence)
            target = GetFirstCamera((FlybyCameraInstance)target);

        var link = new TriggerLink(GetStart(source), GetMiddle(target));

        if (_known.Add(link))
            _links.Add(link);
    }

    private FlybyCameraInstance GetFirstCamera(FlybyCameraInstance camera)
    {
        if (!_firstCameras.TryGetValue(camera.Sequence, out FlybyCameraInstance? first))
        {
            first = FlybyPath.GetCameras(_level, camera.Sequence).FirstOrDefault() ?? camera;
            _firstCameras.Add(camera.Sequence, first);
        }

        return first;
    }

    private Vector3 GetStart(ObjectInstance source)
    {
        if (source is not TriggerInstance { Room: { } room, Area: var area })
            return GetMiddle((PositionBasedObjectInstance)source);

        float x = (area.X0 + area.X1 + 1) * 0.5f;
        float z = (area.Y0 + area.Y1 + 1) * 0.5f;
        SectorSurface floor = room.Sectors[(int)x, (int)z].Floor;

        return room.WorldPos + new Vector3(x * Level.SectorSizeUnit, (floor.Min + floor.Max) * 0.5f + StartHeight, z * Level.SectorSizeUnit);
    }

    // The place of an object with a model is at its feet, and the one of a door at its hinge, so the link goes to the middle of its box.
    private Vector3 GetMiddle(PositionBasedObjectInstance instance)
        => ObjectBox.TryGet(instance, _level.Settings, out Matrix4x4 transform, out _) ? transform.Translation : instance.WorldPosition;
}
