using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;

namespace TombEditor.TriggerLinks;

/// <summary>
/// Finds the objects that the nodes of an event name. What a function of the level script does with an object is not known, so an event that calls one has none.
/// </summary>
/// <remarks>The function of a node says which of its values are names of objects. A node whose function is not known names none.</remarks>
internal sealed class EventObjects
{
    private static readonly HashSet<string> s_objectTypes = ["Moveables", "Statics", "Cameras", "Sinks", "FlybyCameras", "Volumes"];

    private readonly Dictionary<string, ObjectId> _names = [];
    private readonly Dictionary<string, NodeFunctionInfo> _functions = [];
    private readonly Dictionary<LevelEvent, IReadOnlyList<ObjectId>> _found = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Initializes a new instance of the <see cref="EventObjects"/> class.
    /// </summary>
    /// <param name="objects">The objects of the level.</param>
    /// <param name="functions">The functions that nodes can have.</param>
    public EventObjects(IEnumerable<LevelObject> objects, IReadOnlyList<NodeFunctionInfo> functions)
    {
        // The first one of a name counts.
        foreach (NodeFunctionInfo function in functions)
            _functions.TryAdd(function.Name, function);

        // Most engines have no functions, so the names of their objects are of no use.
        if (_functions.Count == 0)
            return;

        foreach (LevelObject instance in objects)
        {
            if (instance.LuaName is { } name)
                _names.TryAdd(name, instance.Id);
        }
    }

    /// <summary>
    /// Finds the objects of an event.
    /// </summary>
    /// <param name="levelEvent">The event.</param>
    /// <returns>The objects. One that several nodes name can be there more than once.</returns>
    public IReadOnlyList<ObjectId> Find(LevelEvent levelEvent)
    {
        if (levelEvent.UsesFunction || levelEvent.Nodes.Count == 0 || _names.Count == 0)
            return [];

        if (!_found.TryGetValue(levelEvent, out IReadOnlyList<ObjectId>? objects))
            _found.Add(levelEvent, objects = [.. GetNodes(levelEvent).SelectMany(Find)]);

        return objects;
    }

    private static IEnumerable<EventNode> GetNodes(LevelEvent levelEvent)
    {
        // A chain can be long, so there is no recursion.
        var open = new Stack<EventNode>(levelEvent.Nodes.Reverse());

        while (open.TryPop(out EventNode? node))
        {
            yield return node;

            if (node.Next is { } next)
                open.Push(next);

            if (node.Else is { } other)
                open.Push(other);
        }
    }

    // A node can have more values than its function takes.
    private IEnumerable<ObjectId> Find(EventNode node)
    {
        if (!_functions.TryGetValue(node.Function, out NodeFunctionInfo? function))
            yield break;

        foreach ((EventNodeValue value, NodeArgumentInfo argument) in node.Values.Zip(function.Arguments))
        {
            if (s_objectTypes.Contains(argument.Type) && value.Value is ['"', .. { Length: > 0 } name, '"'] && _names.TryGetValue(name, out ObjectId instance))
                yield return instance;
        }
    }
}
