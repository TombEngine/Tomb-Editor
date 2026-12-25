#nullable enable

using System.Collections.Generic;
using TombEditor.Documents;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The names, the script ids, the values and the Lua properties of an object, as the commands and the windows of the properties read and set them.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="document">Announces the changes of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="edit">Changes the values of an object.</param>
/// <param name="luaProperties">Reads and sets Lua properties.</param>
/// <param name="lookup">Finds and describes objects.</param>
public sealed class ObjectProperties(
    LevelSession session,
    EditorUndoManager history,
    ILevelDocument document,
    ISelectionService selection,
    ObjectPropertyEdit edit,
    ObjectLuaProperties luaProperties,
    ObjectLookup lookup)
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

    /// <summary>Changes the property values of one object, as its property window does: the values that the arguments give, checked against the kind of the object and the game version first.</summary>
    /// <param name="target">The object.</param>
    /// <param name="arguments">The values; a value that is left out stays as it is.</param>
    /// <param name="triangles">Watches the shape of a ghost block.</param>
    /// <returns>The names of the values that changed.</returns>
    public IReadOnlyList<string> Edit(ObjectInstance target, EditObjectArguments arguments, TriangleGuard triangles)
        => edit.Apply(target, arguments, triangles);

    /// <summary>Reads the Lua properties of a moveable or a static mesh, as the item properties panel lists them.</summary>
    /// <param name="target">The object.</param>
    /// <returns>The object with every property that the catalog of its slot defines.</returns>
    /// <exception cref="CommandRefusedException">The object is not a moveable or a static mesh, or the game version has no Lua properties.</exception>
    public LuaPropertiesResult GetLuaProperties(ObjectInstance target)
    {
        IReadOnlyList<LuaPropertyEntry> properties = luaProperties.Read(target);
        ObjectResult described = lookup.Describe(target);

        return new LuaPropertiesResult(described.Object, described.Fingerprint, properties);
    }

    /// <summary>Sets Lua properties of a moveable or a static mesh as one undo step; every value is checked before any changes.</summary>
    /// <param name="target">The object.</param>
    /// <param name="changes">The properties to set, a value of <see langword="null"/> resetting one to its default.</param>
    /// <returns>The names of the properties whose value changed; empty when nothing changed, and then no undo step was made.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">A name is unknown or given twice, or a value does not fit its property.</exception>
    /// <exception cref="CommandRefusedException">The object or the game version has no Lua properties, or a nonzero OCB overrides a property.</exception>
    public IReadOnlyList<string> SetLuaProperties(ObjectInstance target, IReadOnlyList<LuaPropertyChange>? changes)
        => luaProperties.Set(target, changes);
}
