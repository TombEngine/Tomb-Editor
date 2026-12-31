using System;
using System.Collections.Generic;
using System.Linq;
using TombIDE.Core.Engines;

namespace TombIDE.Presentation.Game;

/// <summary>
/// The ids of the commands of the Game page that the Command Center lists and the user can bind a key to. A command runs from anywhere: it goes to the Game page, brings its
/// section into view, and then does its work. An id never changes once it ships, because the file of the user's key bindings refers to it.
/// </summary>
/// <remarks>
/// The command host of the shell also holds the commands of an agent, and it refuses two commands of one id. Rename Launcher, Change Launcher Icon and Change Splash Picture ask the user
/// (<c>game.choose...</c>); the commands of an agent that do the same with arguments are <c>game.renameLauncher</c>, <c>game.changeIcon</c> and <c>game.changeSplash</c>.
/// </remarks>
public static class GameCommandIds
{
	/// <summary>Renames the launcher (Rename Launcher...).</summary>
	public const string RenameLauncher = "game.chooseLauncherName";

	/// <summary>Asks for another icon for the launcher (Change Launcher Icon...).</summary>
	public const string ChangeIcon = "game.chooseIcon";

	/// <summary>Writes the default icon of the engine into the launcher (Reset Launcher Icon to Default).</summary>
	public const string ResetIcon = "game.resetIcon";

	/// <summary>Asks for another picture for the splash screen (Change Splash Picture...).</summary>
	public const string ChangeSplash = "game.chooseSplash";

	/// <summary>Goes to the bars of the splash screen and puts the keyboard focus on the first of their controls (Edit Splash Screen Bars).</summary>
	public const string EditSplashBars = "game.editSplashBars";

	/// <summary>Runs the launcher with <c>-p</c> to show the splash screen (Live Preview of the Splash Screen).</summary>
	public const string SplashLivePreview = "game.splashLivePreview";

	/// <summary>Asks for another script folder (Change Script Folder...).</summary>
	public const string ChangeScriptFolder = "game.changeScriptFolder";

	/// <summary>Asks for another levels folder (Change Levels Folder...).</summary>
	public const string ChangeLevelsFolder = "game.changeLevelsFolder";

	/// <summary>Asks for another plugins folder (Change Plugins Folder...).</summary>
	public const string ChangePluginsFolder = "game.changePluginsFolder";

	/// <summary>Shows the engine folder in the file explorer.</summary>
	public const string OpenEngineFolder = "game.openEngineFolder";

	/// <summary>Shows the script folder in the file explorer.</summary>
	public const string OpenScriptFolder = "game.openScriptFolder";

	/// <summary>Shows the levels folder in the file explorer.</summary>
	public const string OpenLevelsFolder = "game.openLevelsFolder";

	/// <summary>Opens the log that the game wrote last, in the program that the shell associates with it (Open Game Log).</summary>
	public const string OpenLog = "game.openLog";

	/// <summary>Goes to the next problem of the Game page (F8).</summary>
	public const string NextProblem = "game.nextProblem";

	/// <summary>Goes to the previous problem of the Game page (Shift+F8).</summary>
	public const string PreviousProblem = "game.previousProblem";

	private const string SlotPrefix = "game.changeSlot.";

	/// <summary>
	/// Gets the id of the command that asks for another picture of a slot (Change Legal Screen...). The slots are data of the engines, so the id follows the id of the slot.
	/// </summary>
	/// <param name="slotId">The id of the slot.</param>
	/// <returns>The id of the command.</returns>
	public static string ChangeSlot(string slotId)
		=> SlotPrefix + slotId;

	/// <summary>
	/// Tells whether an id is the id of a command of the Game page.
	/// </summary>
	/// <param name="commandId">The id.</param>
	/// <returns><see langword="true"/> when the Game page answers it.</returns>
	public static bool IsGameCommand(string commandId)
		=> commandId.StartsWith("game.", StringComparison.Ordinal);

	/// <summary>
	/// Tells whether a command of the Game page runs from any page: it goes to the Game page first. Stepping through the problems works only while the page is shown, as F8 does in the Scripting Studio.
	/// </summary>
	/// <param name="commandId">The id.</param>
	/// <returns><see langword="true"/> when the command runs from any page.</returns>
	public static bool RunsFromAnyPage(string commandId)
		=> IsGameCommand(commandId) && commandId is not (NextProblem or PreviousProblem);

	/// <summary>
	/// Gets the slot that a command of the pictures is about.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <returns>The id of the slot, or <see langword="null"/> when the command is not <see cref="ChangeSlot(string)"/> of a slot.</returns>
	public static string? GetSlotId(string commandId)
		=> commandId.StartsWith(SlotPrefix, StringComparison.Ordinal) ? commandId[SlotPrefix.Length..] : null;

	/// <summary>
	/// Gets the commands that change a picture, one for each slot that any engine has, with the key of the title of each: the title is made from the label of the slot ("Change Legal Screen...").
	/// </summary>
	/// <returns>The slots, in the order of the catalog.</returns>
	public static IReadOnlyList<(string CommandId, string TitleKey)> GetSlotCommands()
		=> [.. EngineCatalog.BuiltIn.Engines
			.SelectMany(static engine => engine.Images.Slots)
			.DistinctBy(static slot => slot.Id)
			.Select(static slot => (ChangeSlot(slot.Id), "TombIDE.Shell.Commands." + "GameChange" + slot.LabelKey[(slot.LabelKey.LastIndexOf('.') + 1)..]))];

	/// <summary>Gets the ids of every command of the Game page that is not a slot's.</summary>
	public static IReadOnlyList<string> Fixed { get; } =
	[
		RenameLauncher,
		ChangeIcon,
		ResetIcon,
		ChangeSplash,
		EditSplashBars,
		SplashLivePreview,
		ChangeScriptFolder,
		ChangeLevelsFolder,
		ChangePluginsFolder,
		OpenEngineFolder,
		OpenScriptFolder,
		OpenLevelsFolder,
		OpenLog,
		NextProblem,
		PreviousProblem
	];
}
