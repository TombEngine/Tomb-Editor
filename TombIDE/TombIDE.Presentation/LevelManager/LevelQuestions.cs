using Nickelony.Toolkit.Localization;
using System.Threading.Tasks;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// The questions about a level that are the same whoever asks for the change.
/// </summary>
public static class LevelQuestions
{
	/// <summary>
	/// Asks whether a level may be deleted.
	/// </summary>
	/// <param name="prompts">Asks the user.</param>
	/// <param name="text">The texts.</param>
	/// <param name="levelName">The name of the level.</param>
	/// <param name="recyclesFolder">Whether the folder of the level goes into the recycle bin (<see cref="LevelSteps.RecyclesFolder"/>).</param>
	/// <returns><see langword="true"/> when the user agreed.</returns>
	public static Task<bool> ConfirmDeleteAsync(IShellPrompts prompts, Localizer text, string levelName, bool recyclesFolder)
		=> prompts.ConfirmAsync(
			text["TombIDE.Shell.LevelManager.Delete.Title"],
			text.Format(recyclesFolder ? "TombIDE.Shell.LevelManager.Delete.Folder" : "TombIDE.Shell.LevelManager.Delete.List", levelName),
			text[recyclesFolder ? "TombIDE.Shell.LevelManager.Delete.Confirm" : "TombIDE.Shell.LevelManager.Delete.ConfirmList"],
			text["TombIDE.Shell.LevelManager.Delete.Cancel"]);
}
