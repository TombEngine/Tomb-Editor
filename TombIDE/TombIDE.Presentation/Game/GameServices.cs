using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using TombIDE.Core.Game;
using TombIDE.Core.Launching;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;
using TombIDE.Core.Settings;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;

namespace TombIDE.Presentation.Game;

/// <summary>
/// What the Game page needs from the application: the services of Core that read and change the pictures, the launcher and the splash screen of a project, the programs that
/// show a folder or a file, and the ways to tell the user what happened. The page of one session takes the session as input, so none of these services knows which project it works for.
/// </summary>
/// <param name="Images">Reads, checks and writes the pictures of the slots of the engine and the splash picture.</param>
/// <param name="Icons">Reads and changes the icon of the launcher.</param>
/// <param name="LauncherNames">Checks the new name of the launcher and renames it.</param>
/// <param name="Splash">Reads and writes <c>splash.xml</c>.</param>
/// <param name="Launcher">Decides whether Live Preview can run, and runs it.</param>
/// <param name="Logs">Finds the logs that the game wrote.</param>
/// <param name="Folders">Plans and applies a change of the script, levels or plugins folder.</param>
/// <param name="Starter">Shows a folder or a file in the file explorer, and opens a log of the game.</param>
/// <param name="Dialogs">Asks for files and folders.</param>
/// <param name="Prompts">Tells the user what could not be done, and asks before a change of a folder.</param>
/// <param name="Status">Where the page tells what it did, with Undo.</param>
/// <param name="Dispatcher">Brings a change of the project, which comes from any thread, to the UI thread.</param>
/// <param name="Shortcuts">The shortcut that a tooltip names.</param>
/// <param name="Clipboard">Copies the full path of a folder.</param>
/// <param name="Settings">The settings of the IDE, where the screen shape of the previews is kept.</param>
/// <param name="Text">The texts.</param>
public sealed record GameServices(
	IImageSlotStore Images,
	ILauncherIconService Icons,
	ILauncherRenamer LauncherNames,
	ISplashSettingsStore Splash,
	IGameLauncher Launcher,
	IGameLogReader Logs,
	ProjectFolderService Folders,
	IProgramStarter Starter,
	IDialogService Dialogs,
	IShellPrompts Prompts,
	IShellStatus Status,
	IUiDispatcher Dispatcher,
	IShortcutTexts Shortcuts,
	ITextClipboard Clipboard,
	IIdeSettingsStore Settings,
	Localizer Text);
