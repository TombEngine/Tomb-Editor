using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// The menus of Tomb Editor that open with a right click and can hold commands of extensions (<see cref="ExtensionCommand.ContextMenus"/>). <see cref="ILevelSelection"/> tells such a command
/// what it is for: when something that is not selected was clicked, the editor selects it before the command runs, and not before.
/// </summary>
/// <example>
/// <code>
/// registration.Add(new ExtensionCommand("Export", "Export the object...", ExportAsync)
/// {
///     ContextMenus = [LevelMenus.Object],
///     Unavailable = () =&gt; selection.Objects.Count == 1 ? null : "Select one object."
/// });
/// </code>
/// </example>
public static class LevelMenus
{
    /// <summary>Gets the menu of an object, in the 3D view and in the list of the objects.</summary>
    public static ContextMenuPlace Object { get; } = new("level.object");

    /// <summary>Gets the menu of the selected sectors or of another sector, in the 3D view.</summary>
    public static ContextMenuPlace Sectors { get; } = new("level.sectors");

    /// <summary>Gets the menu of a room, in the 2D map and in the list of the rooms.</summary>
    public static ContextMenuPlace Room { get; } = new("level.room");

    /// <summary>Gets the menu of the 3D view where nothing is under the pointer.</summary>
    public static ContextMenuPlace View { get; } = new("level.view");
}
