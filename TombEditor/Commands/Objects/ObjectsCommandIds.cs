#nullable enable

namespace TombEditor.Commands.Objects;

/// <summary>
/// The ids of the cores of the Objects command group: the Actions and the Query that an agent runs with explicit arguments. The interactive ids of the group (the names in the interactive command table)
/// are not here: they stay the ids of the menu, the toolbar and the keys.
/// </summary>
public static class ObjectsCommandIds
{
    /// <summary>The Query that lists the objects of a room with their addresses and the fingerprint of the list.</summary>
    public const string List = "objects.list";

    /// <summary>The Query that reads one object in full: its address and every value of its kind.</summary>
    public const string Get = "objects.get";

    /// <summary>Rotates an object by an angle around an axis.</summary>
    public const string Rotate = "objects.rotate";

    /// <summary>Moves an object by a distance.</summary>
    public const string Move = "objects.move";

    /// <summary>Moves an object to another room.</summary>
    public const string MoveToRoom = "objects.move-to-room";

    /// <summary>Sets the Lua name of an object.</summary>
    public const string Rename = "objects.rename";

    /// <summary>Adds an object to a sector of a room.</summary>
    public const string Add = "objects.add";

    /// <summary>Adds ghost blocks to the free sectors of an area of a room.</summary>
    public const string AddGhostBlocks = "objects.add-ghost-blocks";

    /// <summary>Places the Lara object in a sector of a room.</summary>
    public const string MoveLara = "objects.move-lara";

    /// <summary>Gives an object a script id, if it has none.</summary>
    public const string AssignScriptId = "objects.assign-script-id";

    /// <summary>Gives every object that supports a Lua name and has none a generated name.</summary>
    public const string GenerateLuaNames = "objects.generate-lua-names";

    /// <summary>Splits a sector based object (a trigger, a portal, a ghost block) at the border of an area.</summary>
    public const string SplitSectorObject = "objects.split-sector-object";

    /// <summary>Deletes an object.</summary>
    public const string Delete = "objects.delete";

    /// <summary>Sets the color of the static meshes of rooms.</summary>
    public const string ColorStaticMeshes = "objects.color-static-meshes";

    /// <summary>Changes the property values of an object: those of its property window.</summary>
    public const string Edit = "objects.edit";

    /// <summary>Places copies of an object with all its properties in sectors of rooms.</summary>
    public const string Duplicate = "objects.duplicate";

    /// <summary>Replaces every moveable or static mesh of one id with another id.</summary>
    public const string Replace = "objects.replace";

    /// <summary>The Query that lists the Lua properties of a moveable or a static mesh with their types, defaults and values.</summary>
    public const string GetLuaProperties = "objects.get-lua-properties";

    /// <summary>Sets Lua properties of a moveable or a static mesh, as the item properties panel does.</summary>
    public const string SetLuaProperties = "objects.set-lua-properties";
}
