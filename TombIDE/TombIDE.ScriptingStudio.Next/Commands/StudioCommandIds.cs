namespace TombIDE.ScriptingStudio.Commands;

/// <summary>
/// The ids of the commands of the studio, in the <c>area.action</c> form (plan T4). A slice adds the ids of its own commands here, so the
/// key declarations, the menu placement and the tests name one string.
/// </summary>
public static class StudioCommandIds
{
	/// <summary>Goes back to the previous place in the navigation history.</summary>
	public const string NavigationBack = "navigation.back";

	/// <summary>Goes forward again in the navigation history.</summary>
	public const string NavigationForward = "navigation.forward";

	/// <summary>Goes to the place of the last edit.</summary>
	public const string NavigationLastEdit = "navigation.lastEdit";

	/// <summary>Shows or hides the toolbar row.</summary>
	public const string ViewToolbar = "view.toolbar";

	/// <summary>Switches to the built-in default layout.</summary>
	public const string ViewLayoutDefault = "view.layout.default";

	/// <summary>Switches to the built-in classic layout.</summary>
	public const string ViewLayoutClassic = "view.layout.classic";

	/// <summary>The prefix of the commands that switch to a layout of the user; the number is the place in the list of the user layouts.</summary>
	public const string ViewLayoutUserPrefix = "view.layout.user.";

	/// <summary>Applies the layout in force again.</summary>
	public const string ViewLayoutReset = "view.layout.reset";

	/// <summary>Saves the arrangement under a name.</summary>
	public const string ViewLayoutSave = "view.layout.save";

	/// <summary>Deletes the layout of the user that is in force.</summary>
	public const string ViewLayoutDelete = "view.layout.delete";
}
