using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using TombIDE.Core.Build;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Processes;
using TombIDE.Core.Publish;
using TombIDE.Core.Settings;
using TombIDE.Core.Utilities;
using TombIDE.Presentation.EngineUpdate;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// What the pages of the Level Manager need from the application: the services of Core that change the list of levels, the programs that open a level, and the ways to tell the user what
/// happened. The pages of one session take the session as input, so none of these services knows which project it works for.
/// </summary>
/// <param name="Levels">Changes the list of levels: the order, the removal, the main <c>.prj2</c> file.</param>
/// <param name="Creator">Creates a level.</param>
/// <param name="Importer">Imports a level.</param>
/// <param name="Scanner">Finds the levels of the levels folder that the project does not list yet.</param>
/// <param name="Renamer">Renames a level.</param>
/// <param name="Builder">Builds levels with the batch mode of the level editor.</param>
/// <param name="Publisher">Makes the release archive of the project.</param>
/// <param name="LogCleaner">Finds and removes the logs and error dumps of the engine.</param>
/// <param name="EngineStatus">The state of the engine of each project, and the update service behind it.</param>
/// <param name="LogFile">Where the log of the application is, for Show Log.</param>
/// <param name="Starter">Starts the level editor and the file explorer.</param>
/// <param name="Tools">Where the programs of the suite are.</param>
/// <param name="Dialogs">Asks for files.</param>
/// <param name="Prompts">Tells the user what could not be done, and asks before something is deleted.</param>
/// <param name="Status">Where the page tells what it did.</param>
/// <param name="Dispatcher">Brings the changes of the project, which come from any thread, to the UI thread.</param>
/// <param name="Shortcuts">The shortcut that a tooltip or a hint names.</param>
/// <param name="Settings">The settings of the IDE, where the height of the Output pane is kept.</param>
/// <param name="Text">The texts.</param>
public sealed record LevelManagerServices(
	ILevelList Levels,
	ILevelCreator Creator,
	ILevelImporter Importer,
	ILevelFolderScanner Scanner,
	ILevelRenamer Renamer,
	IBuildService Builder,
	IPublishService Publisher,
	ILogCleaner LogCleaner,
	EngineStatusTracker EngineStatus,
	ShellLogFile LogFile,
	IProgramStarter Starter,
	SuiteTools Tools,
	IDialogService Dialogs,
	IShellPrompts Prompts,
	IShellStatus Status,
	IUiDispatcher Dispatcher,
	IShortcutTexts Shortcuts,
	IIdeSettingsStore Settings,
	Localizer Text);
