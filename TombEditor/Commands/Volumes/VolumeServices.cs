#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Commands.LevelInfo;
using TombEditor.Commands.Objects;
using TombEditor.Composition;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Commands.Volumes;

/// <summary>
/// The cores of the Volumes command group (see <see cref="IVolumeServices"/>). The service holds no state: it reads the editor of the accessor when a method runs.
/// </summary>
/// <param name="editor">Gives the editor.</param>
/// <param name="objects">Finds the rooms and the objects that the arguments name.</param>
/// <param name="levelInfo">Reads the event sets back for the answers.</param>
public sealed class VolumeServices(EditorAccessor editor, IObjectServices objects, ILevelInfoServices levelInfo) : IVolumeServices
{
    // The limits of the size of a box volume: BoxVolumeInstance.Size clamps each axis to them.
    private const float MinBoxSize = 32.0f;
    private const float MaxBoxSize = ushort.MaxValue;

    // A sphere volume stores a scale from 1 to 128 and is 128 units per step of the scale across (SphereVolumeInstance.Size and Scale).
    private const float SphereUnit = 128.0f;
    private const float MaxSphereScale = 128.0f;

    private Editor Current
        => editor.Current;

    private Level Level
        => Current.Level;

    private LevelSettings Settings
        => Level.Settings;

    /// <inheritdoc />
    public VolumeResult Add(AddVolumeArguments arguments)
    {
        EnsureTombEngine();

        Room room = objects.ResolveRoom(arguments.Room);

        if (arguments.X < 0 || arguments.Z < 0 || arguments.X >= room.NumXSectors || arguments.Z >= room.NumZSectors)
            throw new CommandInvalidArgumentsException($"The sector ({arguments.X}, {arguments.Z}) is outside the room, which has {room.NumXSectors} by {room.NumZSectors} sectors.");

        EventSet? eventSet = arguments.EventSet is { } reference ? FindSet(EventSetKind.Volume, reference).Set : null;
        VolumeInstance volume = arguments.Shape switch
        {
            VolumeShape.Box => NewBox(arguments),
            VolumeShape.Sphere => NewSphere(arguments),
            _ => throw new CommandInvalidArgumentsException("The shape must be box or sphere.")
        };

        volume.EventSet = eventSet;
        volume.Enabled = arguments.Enabled;
        volume.DetectInAdjacentRooms = arguments.DetectInAdjacentRooms;

        float height = arguments.Height ?? HeightOf(volume) / 2.0f;

        volume.Position = room.GetFloorMidpointPosition(arguments.X, arguments.Z) + new Vector3(0.0f, height, 0.0f);

        Editor current = Current;

        room.AddObject(current.Level, volume);
        EditorActions.AllocateScriptIds([volume]);
        current.ObjectChange(volume, ObjectChangeType.Add);
        current.UndoManager.PushObjectCreated(volume);

        List<string> changed = ["shape", volume is BoxVolumeInstance ? "size" : "diameter"];

        if (arguments.Rotation is not null)
            changed.Add("rotation");

        changed.AddRange(["eventSet", "enabled", "detectInAdjacentRooms"]);

        return Describe(volume, changed);
    }

    /// <inheritdoc />
    public VolumeResult Edit(EditVolumeArguments arguments)
    {
        EnsureTombEngine();

        VolumeInstance volume = objects.Resolve(arguments.Volume) as VolumeInstance
            ?? throw new CommandInvalidArgumentsException("The object is no volume; volumes.list gives the addresses of the volumes.");

        if (arguments.ClearEventSet && arguments.EventSet is not null)
            throw new CommandInvalidArgumentsException("Give either an event set or clearEventSet, not both.");

        BoxVolumeInstance? box = volume as BoxVolumeInstance;
        SphereVolumeInstance? sphere = volume as SphereVolumeInstance;

        if (box is null && (arguments.Size is not null || arguments.Rotation is not null))
            throw new CommandInvalidArgumentsException("A sphere volume has no size and no rotation; give its diameter.");

        if (sphere is null && arguments.Diameter is not null)
            throw new CommandInvalidArgumentsException("A box volume has no diameter; give its size.");

        Vector3? size = arguments.Size is { } boxSize ? CheckSize(boxSize) : null;
        float? scale = arguments.Diameter is { } diameter ? CheckDiameter(diameter) : null;
        EventSet? eventSet = arguments.EventSet is { } reference ? FindSet(EventSetKind.Volume, reference).Set : arguments.ClearEventSet ? null : volume.EventSet;
        bool enabled = arguments.Enabled ?? volume.Enabled;
        bool detect = arguments.DetectInAdjacentRooms ?? volume.DetectInAdjacentRooms;

        // The rotation is compared after the wrap of the setters, so 360 degrees is no change from 0.
        (float Y, float X, float Roll)? rotation = box is not null && arguments.Rotation is { } turn ? Wrapped(turn) : null;

        var changed = new List<string>();

        if (box is not null && size is { } newSize && newSize != box.Size)
            changed.Add("size");

        if (sphere is not null && scale is { } newScale && newScale != sphere.Scale)
            changed.Add("diameter");

        if (box is not null && rotation is { } newRotation && newRotation != (box.RotationY, box.RotationX, box.Roll))
            changed.Add("rotation");

        if (!ReferenceEquals(eventSet, volume.EventSet))
            changed.Add("eventSet");

        if (enabled != volume.Enabled)
            changed.Add("enabled");

        if (detect != volume.DetectInAdjacentRooms)
            changed.Add("detectInAdjacentRooms");

        if (changed.Count == 0)
            return Describe(volume, changed);

        Editor current = Current;

        current.UndoManager.Push(new ObjectStateUndoInstance(current.UndoManager, volume, ObjectStateCaptures.Volume(volume)));

        if (box is not null)
        {
            box.Size = size ?? box.Size;

            if (rotation is { } value)
                (box.RotationY, box.RotationX, box.Roll) = value;
        }

        if (sphere is not null && scale is { } sphereScale)
            sphere.Scale = sphereScale;

        volume.EventSet = eventSet;
        volume.Enabled = enabled;
        volume.DetectInAdjacentRooms = detect;

        current.ObjectChange(volume, ObjectChangeType.Change);

        return Describe(volume, changed);
    }

    /// <inheritdoc />
    public EventSetResult AddEventSet(AddEventSetArguments arguments)
    {
        EnsureTombEngine();

        List<EventSet> list = ListOf(arguments.Kind);
        string name = CheckName(arguments.Name, list, null);

        if (arguments.Kind == EventSetKind.Global && arguments.Activators is not null)
            throw new CommandInvalidArgumentsException("A global event set has no activators; the game runs it at level events.");

        EventSet set = arguments.Kind == EventSetKind.Volume ? new VolumeEventSet() : new GlobalEventSet();

        set.Name = name;
        set.Folder = arguments.Folder ?? string.Empty;

        if (set is VolumeEventSet volumeSet && arguments.Activators is { } activators)
            volumeSet.Activators = VolumeActivatorFlags.ToFlags(activators);

        IReadOnlyList<EventScript> events = arguments.Events ?? [];

        CheckEvents(arguments.Kind, events);

        foreach (EventScript script in events)
            Apply(set.Events[script.Type], script);

        Editor current = Current;
        EventSetsSnapshot before = EventSetsSnapshot.Capture(current.Level);

        list.Add(set);
        current.UndoManager.PushEventSetsChanged(before);
        current.EventSetsChange();

        List<string> changed = ["name", "folder"];

        if (set is VolumeEventSet)
            changed.Add("activators");

        changed.AddRange(events.Where(static script => script.Function.Length > 0).Select(static script => Words(script.Type)).Distinct());

        return Answer(arguments.Kind, list.Count - 1, changed, []);
    }

    /// <inheritdoc />
    public EventSetResult EditEventSet(EditEventSetArguments arguments)
    {
        EnsureTombEngine();

        List<EventSet> list = ListOf(arguments.Kind);
        (EventSet set, int index) = FindSet(arguments.Kind, arguments.Set);

        if (arguments.Kind == EventSetKind.Global && arguments.Activators is not null)
            throw new CommandInvalidArgumentsException("A global event set has no activators; the game runs it at level events.");

        string oldName = set.Name ?? string.Empty;
        string name = arguments.Name is { } newName ? CheckName(newName, list, set) : oldName;
        string folder = arguments.Folder ?? set.Folder ?? string.Empty;
        IReadOnlyList<EventScript> events = arguments.Events ?? [];

        CheckEvents(arguments.Kind, events);

        foreach (EventScript script in events)
        {
            Event existing = set.Events[script.Type];

            if (existing.Mode == EventSetMode.NodeEditor && existing.Nodes.Count > 0 && !arguments.ReplaceNodes)
                throw new CommandRefusedException($"The event {Words(script.Type)} of the set '{oldName}' runs node chains made in the node editor; pass replaceNodes to replace them with a script function.", PopupType.Warning);
        }

        var changed = new List<string>();

        if (name != oldName)
            changed.Add("name");

        if (folder != (set.Folder ?? string.Empty))
            changed.Add("folder");

        VolumeActivators? activators = arguments.Activators is { } given ? VolumeActivatorFlags.ToFlags(given) : null;

        if (set is VolumeEventSet volumeSet && activators is { } flags && flags != volumeSet.Activators)
            changed.Add("activators");

        changed.AddRange(events.Where(script => !SameEvent(set.Events[script.Type], script)).Select(static script => Words(script.Type)).Distinct());

        if (changed.Count == 0)
            return Answer(arguments.Kind, index, changed, []);

        Editor current = Current;
        EventSetsSnapshot before = EventSetsSnapshot.Capture(current.Level);

        if (name != oldName)
        {
            // The event set editor renames in the same way: the node chains of the sets of the list follow the new name.
            EditorActions.ReplaceEventSetNames(list, oldName, name);
            set.Name = name;
        }

        set.Folder = folder;

        if (set is VolumeEventSet changedSet && activators is { } newFlags)
            changedSet.Activators = newFlags;

        foreach (EventScript script in events)
            Apply(set.Events[script.Type], script);

        current.UndoManager.PushEventSetsChanged(before);
        current.EventSetsChange();

        if (changed.Contains("name"))
        {
            foreach (VolumeInstance volume in current.Level.GetAllObjects().OfType<VolumeInstance>().Where(volume => ReferenceEquals(volume.EventSet, set)))
                current.ObjectChange(volume, ObjectChangeType.Change);
        }

        IReadOnlyList<TriggerEntry> stale = name != oldName ? TriggersNaming(arguments.Kind, oldName) : [];

        return Answer(arguments.Kind, index, changed, stale);
    }

    /// <inheritdoc />
    public RemoveEventSetResult RemoveEventSet(RemoveEventSetArguments arguments)
    {
        EnsureTombEngine();

        List<EventSet> list = ListOf(arguments.Kind);
        (EventSet set, int index) = FindSet(arguments.Kind, arguments.Set);
        EventSetInfo removed = InfoOf(arguments.Kind, index);

        Editor current = Current;
        EventSetsSnapshot before = EventSetsSnapshot.Capture(current.Level);
        List<VolumeInstance> volumes = [.. current.Level.GetAllObjects().OfType<VolumeInstance>().Where(volume => ReferenceEquals(volume.EventSet, set))];

        // The event set editor removes a set in the same way (EditorActions.DeleteEventSet): the volumes that ran it run none.
        list.RemoveAt(index);

        foreach (VolumeInstance volume in volumes)
        {
            volume.EventSet = null;
            current.ObjectChange(volume, ObjectChangeType.Change);
        }

        current.UndoManager.PushEventSetsChanged(before);
        current.EventSetsChange();

        EventSetListResult sets = levelInfo.ListEventSets();

        return new RemoveEventSetResult(arguments.Kind, removed, volumes.Count, TriggersNaming(arguments.Kind, set.Name ?? string.Empty), sets.Fingerprint);
    }

    private static BoxVolumeInstance NewBox(AddVolumeArguments arguments)
    {
        if (arguments.Diameter is not null)
            throw new CommandInvalidArgumentsException("A box volume has no diameter; give its size.");

        var box = new BoxVolumeInstance();

        if (arguments.Size is { } size)
            box.Size = CheckSize(size);

        if (arguments.Rotation is { } rotation)
            (box.RotationY, box.RotationX, box.Roll) = Wrapped(rotation);

        return box;
    }

    private static SphereVolumeInstance NewSphere(AddVolumeArguments arguments)
    {
        if (arguments.Size is not null || arguments.Rotation is not null)
            throw new CommandInvalidArgumentsException("A sphere volume has no size and no rotation; give its diameter.");

        return new SphereVolumeInstance { Scale = CheckDiameter(arguments.Diameter ?? Level.SectorSizeUnit) };
    }

    private static float HeightOf(VolumeInstance volume)
        => volume switch
        {
            BoxVolumeInstance box => box.Size.Y,
            SphereVolumeInstance sphere => sphere.Size,
            _ => 0.0f
        };

    private static Vector3 CheckSize(ObjectSize size)
    {
        foreach ((string axis, float value) in new[] { ("x", size.X), ("y", size.Y), ("z", size.Z) })
        {
            if (!float.IsFinite(value) || value < MinBoxSize || value > MaxBoxSize)
                throw new CommandInvalidArgumentsException($"The size {value} along {axis} is out of range; give from {MinBoxSize} to {MaxBoxSize} world units.");
        }

        return new Vector3(size.X, size.Y, size.Z);
    }

    private static float CheckDiameter(float diameter)
    {
        if (!float.IsFinite(diameter) || diameter < SphereUnit || diameter > SphereUnit * MaxSphereScale)
            throw new CommandInvalidArgumentsException($"The diameter {diameter} is out of range; give from {SphereUnit} to {SphereUnit * MaxSphereScale} world units.");

        return diameter / SphereUnit;
    }

    private static (float Y, float X, float Roll) Wrapped(VolumeRotation rotation)
    {
        if (!float.IsFinite(rotation.Y) || !float.IsFinite(rotation.X) || !float.IsFinite(rotation.Roll))
            throw new CommandInvalidArgumentsException("The rotation must be finite numbers of degrees.");

        var probe = new BoxVolumeInstance { RotationY = rotation.Y, RotationX = rotation.X, Roll = rotation.Roll };

        return (probe.RotationY, probe.RotationX, probe.Roll);
    }

    private static string CheckName(string name, List<EventSet> list, EventSet? renamed)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new CommandInvalidArgumentsException("The name of an event set cannot be empty.");

        if (list.Any(set => !ReferenceEquals(set, renamed) && set.Name == name))
            throw new CommandInvalidArgumentsException($"The list already has an event set named '{name}'; the names are unique in a list.");

        return name;
    }

    private static void CheckEvents(EventSetKind kind, IReadOnlyList<EventScript> events)
    {
        List<EventType> types = kind == EventSetKind.Volume ? Event.VolumeEventTypes : Event.GlobalEventTypes;

        foreach (EventScript script in events)
        {
            if (!types.Contains(script.Type))
                throw new CommandInvalidArgumentsException($"A {kind.ToString().ToLowerInvariant()} event set has no event {Words(script.Type)}; it has {string.Join(", ", types.Select(static type => Words(type)))}.");

            if (script.CallCounter < 0)
                throw new CommandInvalidArgumentsException($"The call counter {script.CallCounter} of {Words(script.Type)} is out of range; give 0 for no limit or more.");
        }

        IGrouping<EventType, EventScript>? twice = events.GroupBy(static script => script.Type).FirstOrDefault(static group => group.Count() > 1);

        if (twice is not null)
            throw new CommandInvalidArgumentsException($"The event {Words(twice.Key)} is given twice.");
    }

    private static void Apply(Event target, EventScript script)
    {
        target.Mode = EventSetMode.LevelScript;
        target.Function = script.Function ?? string.Empty;
        target.Argument = script.Argument ?? string.Empty;
        target.CallCounter = script.CallCounter;
        target.Enabled = script.Enabled;
        target.Nodes.Clear();
    }

    private static bool SameEvent(Event existing, EventScript script)
        => existing.Mode == EventSetMode.LevelScript &&
           existing.Function == (script.Function ?? string.Empty) &&
           existing.Argument == (script.Argument ?? string.Empty) &&
           existing.CallCounter == script.CallCounter &&
           existing.Enabled == script.Enabled &&
           existing.Nodes.Count == 0;

    private void EnsureTombEngine()
    {
        if (!Level.IsTombEngine)
            throw new CommandRefusedException($"Volumes and event sets are Tomb Engine only; the level is {Settings.GameVersion}.", PopupType.Info);
    }

    private List<EventSet> ListOf(EventSetKind kind)
        => kind == EventSetKind.Volume ? Settings.VolumeEventSets : Settings.GlobalEventSets;

    private (EventSet Set, int Index) FindSet(EventSetKind kind, EventSetReference reference)
    {
        List<EventSet> list = ListOf(kind);
        string what = kind.ToString().ToLowerInvariant();

        if (reference.Index is { } index)
        {
            if (index < 0 || index >= list.Count)
                throw new CommandInvalidArgumentsException($"The level has no {what} event set {index}; it has {list.Count}, and eventSets.list lists them.");

            if (reference.Name is { } expected && list[index].Name != expected)
                throw new CommandInvalidArgumentsException($"The {what} event set {index} is named '{list[index].Name}', not '{expected}'; eventSets.list lists them.");

            return (list[index], index);
        }

        if (reference.Name is { } name)
        {
            int found = list.FindIndex(set => set.Name == name);

            return found >= 0
                ? (list[found], found)
                : throw new CommandInvalidArgumentsException($"The level has no {what} event set named '{name}'; eventSets.list lists them.");
        }

        throw new CommandInvalidArgumentsException("Name the event set by its index or its name.");
    }

    private IReadOnlyList<TriggerEntry> TriggersNaming(EventSetKind kind, string name)
    {
        TriggerTargetType targetType = kind == EventSetKind.Volume ? TriggerTargetType.VolumeEvent : TriggerTargetType.GlobalEvent;
        var book = new ObjectAddressBook(Level);
        var found = new List<TriggerEntry>();

        foreach (TriggerInstance trigger in Level.ExistingRooms.SelectMany(static room => room.Triggers))
        {
            if (trigger.TargetType != targetType || trigger.Target is not TriggerParameterString { } text || text.Value != name)
                continue;

            if (book.Find(trigger) is { } entry)
                found.Add(ObjectDetailsReader.TriggerEntryOf(entry, Level, book));
        }

        return found;
    }

    private EventSetInfo InfoOf(EventSetKind kind, int index)
    {
        EventSetListResult sets = levelInfo.ListEventSets();

        return (kind == EventSetKind.Volume ? sets.VolumeEventSets : sets.GlobalEventSets)[index];
    }

    private EventSetResult Answer(EventSetKind kind, int index, IReadOnlyList<string> changed, IReadOnlyList<TriggerEntry> stale)
    {
        EventSetListResult sets = levelInfo.ListEventSets();
        EventSetInfo info = (kind == EventSetKind.Volume ? sets.VolumeEventSets : sets.GlobalEventSets)[index];

        return new EventSetResult(kind, info, changed, stale, sets.Fingerprint);
    }

    private VolumeResult Describe(VolumeInstance volume, IReadOnlyList<string> changed)
    {
        ObjectAddressBook.Entry entry = new ObjectAddressBook(Level).Find(volume)
            ?? throw new InvalidOperationException("The volume is not part of the level.");

        return new VolumeResult(new VolumeEntry(entry.Summary, entry.Fingerprint, ObjectDetailsReader.Rotation(volume), ObjectDetailsReader.Volume(volume, Settings)), changed);
    }

    private static string Words(EventType type)
    {
        string name = type.ToString();

        return char.ToLowerInvariant(name[0]) + name[1..];
    }
}
