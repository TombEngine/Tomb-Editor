using Nickelony.Toolkit.Localization;
using System.Threading.Tasks;
using TombIDE.Core.LevelManager;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// The questions about a level that are the same whoever asks for the change.
/// </summary>
public static class LevelQuestions
{
	/// <summary>The key of the text for a level that is in the list again after the next look at the levels folder (<see cref="LevelRemovalPlan.ComesBack"/>).</summary>
	public const string ComesBackKey = "TombIDE.Shell.LevelManager.Delete.ComesBack";

	/// <summary>
	/// Asks whether a level may be deleted.
	/// </summary>
	/// <param name="prompts">Asks the user.</param>
	/// <param name="text">The texts.</param>
	/// <param name="levelName">The name of the level.</param>
	/// <param name="plan">What becomes of the folder of the level.</param>
	/// <returns><see langword="true"/> when the user agreed.</returns>
	public static Task<bool> ConfirmDeleteAsync(IShellPrompts prompts, Localizer text, string levelName, LevelRemovalPlan plan)
	{
		string question = plan.Folder switch
		{
			LevelFolderFate.Recycled => text.Format("TombIDE.Shell.LevelManager.Delete.Folder", levelName),
			LevelFolderFate.Link => text.Format("TombIDE.Shell.LevelManager.Delete.Link", levelName),
			LevelFolderFate.Shared => text.Format("TombIDE.Shell.LevelManager.Delete.Shared", levelName, plan.OtherLevel ?? string.Empty),
			_ => text.Format("TombIDE.Shell.LevelManager.Delete.List", levelName)
		};

		return prompts.ConfirmAsync(
			text["TombIDE.Shell.LevelManager.Delete.Title"],
			plan.ComesBack ? question + " " + text[ComesBackKey] : question,
			text[plan.RecyclesFolder ? "TombIDE.Shell.LevelManager.Delete.Confirm" : "TombIDE.Shell.LevelManager.Delete.ConfirmList"],
			text["TombIDE.Shell.LevelManager.Delete.Cancel"]);
	}
}
