using TombLib.Extensions;

namespace TombIDE.Extensions;

/// <summary>
/// The menus of a right click in the script editor that can hold commands of extensions (<see cref="ExtensionCommand.ContextMenus"/>).
/// </summary>
public static class ScriptMenus
{
	/// <summary>
	/// Gets the menu of the text of a script. A right click outside of the selection moves the caret there first, so <see cref="IProjectScripts.GetActive"/> with
	/// <see cref="IOpenProjects.Front"/> says where the user clicked.
	/// </summary>
	public static ContextMenuPlace Editor { get; } = new("script.editor");
}
