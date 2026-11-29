using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using TombIDE.Core.PluginManager;
using TombIDE.Core.Processes;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;

namespace TombIDE.Presentation.PluginManager;

/// <summary>
/// What the Plugin Manager needs from the application: the plugin services of Core, the programs that show a folder or an address, and the ways to tell the user what happened. The page of one
/// session takes the session as input, so none of these services knows which project it works for.
/// </summary>
/// <param name="Plugins">Lists, installs, deploys and removes the plugins of a project.</param>
/// <param name="Starter">Shows the folder of a plugin in the file explorer and opens the page where more plugins are found.</param>
/// <param name="Dialogs">Asks for the zip file or the folder to install from.</param>
/// <param name="Prompts">Tells the user what could not be done, and asks before a plugin is removed.</param>
/// <param name="Status">Where the page tells what it did, and the mini progress bar of an install.</param>
/// <param name="Dispatcher">Brings the progress of an install, which comes from a pool thread, to the UI thread.</param>
/// <param name="Shortcuts">The shortcut that a tooltip names.</param>
/// <param name="Text">The texts.</param>
public sealed record PluginManagerServices(
	IPluginService Plugins,
	IProgramStarter Starter,
	IDialogService Dialogs,
	IShellPrompts Prompts,
	IShellStatus Status,
	IUiDispatcher Dispatcher,
	IShortcutTexts Shortcuts,
	Localizer Text);
