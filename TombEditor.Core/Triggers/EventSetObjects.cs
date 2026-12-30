using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.LevelData.Triggers;
using TombLib.LevelData.VisualScripting;
using TombLib.Utils;

namespace TombEditor.Triggers;

/// <summary>
/// Finds the objects of a level that the nodes of its event sets name (Tomb Engine). What a function of the level script does with an object is not known, so an event that calls one has none.
/// </summary>
/// <remarks>The node catalog says which arguments of a node are names of objects. A node whose function is not in the catalog names none, so without the catalog no event has objects.</remarks>
/// <param name="level">The level, as it is while this is used.</param>
internal sealed class EventSetObjects(Level level)
{
    private static readonly ArgumentType[] s_objectArguments =
        [ArgumentType.Moveables, ArgumentType.Statics, ArgumentType.Cameras, ArgumentType.Sinks, ArgumentType.FlybyCameras, ArgumentType.Volumes];

    private readonly Dictionary<Event, IReadOnlyList<PositionBasedObjectInstance>> _objects = new(ReferenceEqualityComparer.Instance);
    private Dictionary<string, PositionBasedObjectInstance>? _names;
    private Dictionary<string, NodeFunction>? _functions;

    /// <summary>Gets the objects of the event that a trigger runs.</summary>
    /// <param name="trigger">The trigger.</param>
    /// <returns>The objects, none for a trigger that runs no event.</returns>
    public IReadOnlyList<PositionBasedObjectInstance> Of(TriggerInstance trigger)
    {
        int index = TriggerEventSets.IndexOf(level.Settings, trigger);

        if (index < 0 || trigger.Timer is not TriggerParameterUshort type)
            return [];

        EventSet set = trigger.TargetType == TriggerTargetType.VolumeEvent ? level.Settings.VolumeEventSets[index] : level.Settings.GlobalEventSets[index];

        return set.Events.TryGetValue((EventType)type.Key, out Event? levelEvent) ? Of(levelEvent) : [];
    }

    /// <summary>Gets the objects of an event.</summary>
    /// <param name="levelEvent">The event.</param>
    /// <returns>The objects. One that several nodes name can be there more than once.</returns>
    public IReadOnlyList<PositionBasedObjectInstance> Of(Event levelEvent)
    {
        if (levelEvent.Mode != EventSetMode.NodeEditor || levelEvent.Nodes.Count == 0)
            return [];

        if (!_objects.TryGetValue(levelEvent, out IReadOnlyList<PositionBasedObjectInstance>? objects))
        {
            objects = Find(levelEvent);
            _objects.Add(levelEvent, objects);
        }

        return objects;
    }

    private List<PositionBasedObjectInstance> Find(Event levelEvent)
    {
        Dictionary<string, PositionBasedObjectInstance> names = _names ??= ReadNames();
        List<PositionBasedObjectInstance> objects = [];

        if (names.Count == 0)
            return objects;

        _functions ??= ReadFunctions();

        foreach (TriggerNode node in TriggerNode.LinearizeNodes(levelEvent.Nodes))
        {
            if (!_functions.TryGetValue(node.Function, out NodeFunction? function))
                continue;

            for (int i = 0; i < node.Arguments.Count && i < function.Arguments.Count; i++)
            {
                if (!s_objectArguments.Contains(function.Arguments[i].Type))
                    continue;

                // A name stands in quotes. No two objects have the same one.
                if (node.Arguments[i].Value is { Length: > 2 } value && TextExtensions.Unquote(value) is { } name && name.Length < value.Length && names.TryGetValue(name, out PositionBasedObjectInstance? instance))
                    objects.Add(instance);
            }
        }

        return objects;
    }

    // The first function of a name counts, as when an event set gets another name.
    private static Dictionary<string, NodeFunction> ReadFunctions()
    {
        Dictionary<string, NodeFunction> functions = new(StringComparer.Ordinal);

        foreach (NodeFunction function in ScriptingUtils.NodeFunctions)
            functions.TryAdd(function.Signature, function);

        return functions;
    }

    private Dictionary<string, PositionBasedObjectInstance> ReadNames()
    {
        Dictionary<string, PositionBasedObjectInstance> names = new(StringComparer.Ordinal);

        if (!level.Settings.Engine.Objects.HasLuaNames)
            return names;

        foreach (Room room in level.ExistingRooms)
        {
            foreach (PositionBasedObjectInstance instance in room.Objects)
            {
                if (instance is IHasLuaName { LuaName: { Length: > 0 } name })
                    names.TryAdd(name, instance);
            }
        }

        return names;
    }
}
