#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor;

/// <summary>Undo and redo for the script IDs of many objects, such as those that the objects of a level get when it changes to an engine with script IDs.</summary>
public sealed class ScriptIdsUndoInstance : EditorUndoRedoInstance
{
    private readonly IReadOnlyList<PositionAndScriptBasedObjectInstance> _objects;
    private readonly IReadOnlyList<uint?> _undoneIds;

    /// <summary>Creates the step for objects whose IDs changed.</summary>
    /// <param name="parent">The undo manager.</param>
    /// <param name="objects">The objects.</param>
    /// <param name="undoneIds">The IDs that the undo writes back, one for each object. An object keeps its ID when another one took that ID since, or when it is not in the level.</param>
    public ScriptIdsUndoInstance(EditorUndoManager parent, IReadOnlyList<PositionAndScriptBasedObjectInstance> objects, IReadOnlyList<uint?> undoneIds)
        : base(parent, null)
    {
        _objects = objects;
        _undoneIds = undoneIds;

        Valid = static () => true;
        UndoAction = WriteIds;
        RedoInstance = () => new ScriptIdsUndoInstance(Parent, _objects, [.. _objects.Select(static instance => instance.ScriptId)]);
    }

    /// <summary>Gives every object of the level that has no script ID one, as far as there are free ones, and tells the user when they run out.</summary>
    /// <param name="undo">The undo manager of the level.</param>
    /// <returns>The step that takes the IDs back, which the caller pushes, or <see langword="null"/> when no object got one.</returns>
    public static ScriptIdsUndoInstance? GiveMissing(EditorUndoManager undo)
    {
        List<PositionAndScriptBasedObjectInstance> without =
            [.. undo.Level.GetAllObjects().OfType<PositionAndScriptBasedObjectInstance>().Where(static instance => instance.ScriptId is null)];

        ScriptIdTable<IHasScriptID> table = undo.Level.GlobalScriptingIdsTable;
        var given = new List<PositionAndScriptBasedObjectInstance>();

        foreach (PositionAndScriptBasedObjectInstance instance in without)
        {
            if (!table.HasFreeId)
                break;

            instance.AllocateNewScriptId();
            given.Add(instance);
        }

        if (given.Count < without.Count)
            undo.Notifications.Notify($"The level has room for {table.Length} script IDs, so {without.Count - given.Count} objects got none. A script cannot name them.", PopupType.Warning);

        return given.Count == 0 ? null : new ScriptIdsUndoInstance(undo, given, new uint?[given.Count]);
    }

    internal override IEnumerable<Room> FindRooms()
        => _objects.Select(static instance => instance.Room).OfType<Room>();

    private void WriteIds()
    {
        for (int index = 0; index < _objects.Count; index++)
        {
            if (_objects[index].Room is { ExistsInLevel: true })
                _objects[index].TrySetScriptId(_undoneIds[index]);
        }

        Parent.Document.AnnounceObjectChange(_objects, ObjectChangeType.Change);
    }
}
