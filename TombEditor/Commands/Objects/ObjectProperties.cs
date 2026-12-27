#nullable enable

using TombEditor.Documents;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The names and the script ids of objects, as the commands set them.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="document">Announces the changes of the level.</param>
/// <param name="selection">The selection of the user.</param>
public sealed class ObjectProperties(
    LevelSession session,
    EditorUndoManager history,
    ILevelDocument document,
    ISelectionService selection)
{
    /// <summary>Sets the Lua name of an object, as one undo step.</summary>
    /// <param name="target">The object.</param>
    /// <param name="name">The name; empty clears it.</param>
    public void Rename(ObjectInstance target, string name)
    {
        ObjectServices.RequireVersion(session.Level.Settings.Engine.Objects.HasLuaNames, "Object name");

        if (target is not PositionAndScriptBasedObjectInstance named || !named.SupportsLuaName())
            throw new CommandRefusedException("The object has no Lua name in this game version.", PopupType.Warning);

        if (!named.CanSetLuaName(name))
            throw new CommandRefusedException($"The Lua name '{name}' is already used by another object.", PopupType.Warning);

        string? previous = named.LuaName;

        if ((previous ?? string.Empty) == name)
            return;

        named.LuaName = name;

        history.Push(new LuaNamesUndoInstance(history, [named], [name], [previous]));
        document.AnnounceObjectChange(named, ObjectChangeType.Change);
    }

    /// <summary>Gives an object a script id when it has none, as one undo step.</summary>
    /// <param name="target">The object, or <see langword="null"/> when nothing is selected (a refusal).</param>
    /// <returns>The script id of the object.</returns>
    public uint AssignScriptId(ObjectInstance? target)
    {
        ObjectServices.RequireVersion(session.Level.Settings.Engine.Objects.HasScriptIds, "This feature");

        if (target is null)
            throw new CommandRefusedException("Select an object first.", PopupType.Warning);

        if (target is not IHasScriptID scripted)
            throw new CommandRefusedException("The selected object does not have a script ID.", PopupType.Warning);

        if (scripted.ScriptId is null)
        {
            history.Push(new ObjectStateUndoInstance(history, target, ObjectStateCaptures.ScriptId(scripted)));
            scripted.AllocateNewScriptId();
            document.AnnounceObjectChange(target, ObjectChangeType.Change);
        }

        return scripted.ScriptId ?? throw new CommandRefusedException("The object could not get a script ID.", PopupType.Warning);
    }

    /// <summary>Gives every object that supports a Lua name and has none a generated name, as one undo step.</summary>
    /// <returns>The number of objects that were offered a name.</returns>
    public int GenerateLuaNames()
    {
        ObjectServices.RequireVersion(session.Level.Settings.Engine.Objects.HasLuaNames, "Object naming");

        int count = LuaNamesUndoInstance.GenerateMissing(history);

        if (selection.Object is { } selected)
            document.AnnounceObjectChange(selected, ObjectChangeType.Change);

        return count;
    }
}
