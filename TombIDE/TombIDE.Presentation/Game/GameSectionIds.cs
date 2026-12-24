namespace TombIDE.Presentation.Game;

/// <summary>
/// The ids of the sections of the Game page, in the order of the page and of its jump bar. A Command Center entry and the problem list name a section by its id.
/// </summary>
public static class GameSectionIds
{
	/// <summary>The project: its name, the launcher and the locations.</summary>
	public const string Project = "project";

	/// <summary>The notes of the user for AI agents, in the file beside the project file.</summary>
	public const string Notes = "notes";

	/// <summary>The icon of the launcher.</summary>
	public const string Icon = "icon";

	/// <summary>The splash screen: its picture and every setting of <c>splash.xml</c>.</summary>
	public const string Splash = "splash";

	/// <summary>The in-game images: the slots of the engine.</summary>
	public const string Images = "images";
}
