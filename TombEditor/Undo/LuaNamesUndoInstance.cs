#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombLib.LevelData;

namespace TombEditor;

/// <summary>
/// Undo and redo for a change of the Lua names of several objects, such as the generation of names for the unnamed objects.
/// The undo is refused when an object no longer has the name that the step expects (it was renamed since), or when the
/// name that it would restore is used by another object.
/// </summary>
public sealed class LuaNamesUndoInstance : EditorUndoRedoInstance
{
    private readonly IReadOnlyList<PositionAndScriptBasedObjectInstance> _objects;
    private readonly IReadOnlyList<string?> _currentNames;
    private readonly IReadOnlyList<string?> _undoneNames;

    /// <summary>
    /// Creates the step for objects whose names changed from <paramref name="undoneNames"/> to <paramref name="currentNames"/>
    /// (index by index); the undo writes the first back, the redo the second.
    /// </summary>
    public LuaNamesUndoInstance(
        EditorUndoManager parent,
        IReadOnlyList<PositionAndScriptBasedObjectInstance> objects,
        IReadOnlyList<string?> currentNames,
        IReadOnlyList<string?> undoneNames)
        : base(parent, null)
    {
        _objects = objects;
        _currentNames = currentNames;
        _undoneNames = undoneNames;

        Valid = CanWriteNames;
        UndoAction = WriteNames;
        RedoInstance = () => new LuaNamesUndoInstance(Parent, _objects, _undoneNames, _currentNames);
    }

    internal override IEnumerable<Room> FindRooms()
        => _objects.Select(static instance => instance.Room).OfType<Room>();

    /// <summary>
    /// Gives every object that supports a Lua name and has none a generated name, and pushes one undo step that restores the
    /// previous names. Pushes nothing when no name changed. Returns the number of objects that were offered a name.
    /// </summary>
    public static int GenerateMissing(EditorUndoManager undo)
        => GenerateMissing(undo, undo.Level.GetAllObjects().OfType<PositionAndScriptBasedObjectInstance>());

    /// <summary>
    /// Gives an object that has no Lua name a generated one, in one undo step, and announces the change. An object with a name stays as it is.
    /// </summary>
    /// <param name="undo">The undo history of the level of the object.</param>
    /// <param name="target">The object.</param>
    public static void GenerateMissing(EditorUndoManager undo, PositionAndScriptBasedObjectInstance target)
    {
        if (GenerateMissing(undo, [target]) > 0)
            undo.Document.AnnounceObjectChange(target, ObjectChangeType.Change);
    }

    private static int GenerateMissing(EditorUndoManager undo, IEnumerable<PositionAndScriptBasedObjectInstance> objects)
    {
        var unnamed = objects
            .Where(static instance => instance.SupportsLuaName() && string.IsNullOrEmpty(instance.LuaName))
            .ToList();

        var before = unnamed.Select(instance => instance.LuaName).ToList();

        foreach (var instance in unnamed)
            instance.AllocateNewLuaName();

        var changed = Enumerable.Range(0, unnamed.Count).Where(index => unnamed[index].LuaName != before[index]).ToList();

        if (changed.Count > 0)
        {
            undo.Push(new LuaNamesUndoInstance(
                undo,
                [.. changed.Select(index => unnamed[index])],
                [.. changed.Select(index => unnamed[index].LuaName)],
                [.. changed.Select(index => before[index])]));
        }

        return unnamed.Count;
    }

    private bool CanWriteNames()
    {
        for (int index = 0; index < _objects.Count; index++)
        {
            if (_objects[index].Room is not { ExistsInLevel: true } || _objects[index].LuaName != _currentNames[index])
                return false;
        }

        var wanted = _undoneNames.Where(name => !string.IsNullOrEmpty(name)).ToHashSet();

        if (wanted.Count == 0)
            return true;

        var ours = _objects.ToHashSet();

        return !Parent.Level.GetAllObjects()
            .OfType<PositionAndScriptBasedObjectInstance>()
            .Any(instance => !ours.Contains(instance) && instance.LuaName is { } name && wanted.Contains(name));
    }

    private void WriteNames()
    {
        for (int index = 0; index < _objects.Count; index++)
            _objects[index].LuaName = _undoneNames[index];

        Parent.Document.AnnounceObjectChange(_objects, ObjectChangeType.Change);
    }
}
