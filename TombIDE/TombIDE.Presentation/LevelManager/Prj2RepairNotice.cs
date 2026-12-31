using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TombIDE.Core.ProjectSetup;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// Tells the user which levels of an older version of the level editor were repaired when their files got the game settings of the project. The files are written, so the level editor cannot
/// tell it any more.
/// </summary>
internal static class Prj2RepairNotice
{
	/// <summary>Shows the message of the level editor for each file, or nothing when there is none.</summary>
	/// <param name="prompts">The prompts of the shell.</param>
	/// <param name="title">The title of the box.</param>
	/// <param name="repairs">The repaired files.</param>
	/// <returns>A task that is complete when the user closed the box.</returns>
	public static Task ShowAsync(IShellPrompts prompts, string title, IReadOnlyList<Prj2Repair> repairs)
		=> repairs.Count == 0 ? Task.CompletedTask : prompts.ShowInformationAsync(title, Describe(repairs));

	private static string Describe(IReadOnlyList<Prj2Repair> repairs)
		=> string.Join(Environment.NewLine + Environment.NewLine, repairs.Select(static repair => Path.GetFileName(repair.FilePath) + ":" + Environment.NewLine + repair.Message));
}
