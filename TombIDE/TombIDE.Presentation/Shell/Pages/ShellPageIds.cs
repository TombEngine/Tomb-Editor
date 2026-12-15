namespace TombIDE.Presentation.Shell.Pages;

/// <summary>
/// The ids of the mode pages of a session: what <see cref="Navigation.NavigationEntry.PageId"/> holds for a mode of the sidebar. A page of a later phase takes its own id from the slice
/// that builds it.
/// </summary>
public static class ShellPageIds
{
	/// <summary>The Level Manager, the page that a new session starts on.</summary>
	public const string Levels = "levels";

	/// <summary>The Scripting Studio.</summary>
	public const string Script = "script";

	/// <summary>The Plugin Manager of the engines that have plugins.</summary>
	public const string Plugins = "plugins";

	/// <summary>The Game page, which holds the project, the launcher icon, the splash screen and the in-game images (it replaces the Utilities of the old IDE).</summary>
	public const string Game = "game";

	/// <summary>The New Level page of the Level Manager (step 6.3).</summary>
	public const string NewLevel = "levels.new";

	/// <summary>The Import Level page of the Level Manager (step 6.3); its navigation entry carries the <c>.prj2</c> file that is imported.</summary>
	public const string ImportLevel = "levels.import";

	/// <summary>The Publish page of the Level Manager (step 6.7).</summary>
	public const string Publish = "levels.publish";

	/// <summary>The Update Engine page of the Level Manager (step 6.6), which the engine item of the status bar opens.</summary>
	public const string UpdateEngine = "update";
}
