using System.Collections.Generic;
using System.Linq;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// The stage of a startup or stop step (phase 5 review #6). The host runs the steps stage by stage; inside a stage they run in registration order.
/// </summary>
/// <remarks>
/// The order of the stages is the contract between the slices: the answer to "does this step need the window, the language modules or the restored
/// tabs" is the stage, so adding a slice or moving an <c>Add...</c> call can no longer reorder the startup. The menus of the window are in the order
/// of the first registration of a command, which is the stage and then the registration order, and a test pins the resolved order.
/// </remarks>
public enum StudioStage
{
	/// <summary>
	/// Reads what the project needs before anything is shown: the settings, the named layouts, the legacy backups.
	/// </summary>
	Load = 0,

	/// <summary>
	/// Starts the services the commands lean on: the file watcher, the navigation service, the reference group.
	/// </summary>
	Services = 100,

	/// <summary>
	/// Registers the commands of the core: the File, Edit, Document, Options, Navigation, View and Layout menus.
	/// </summary>
	Commands = 200,

	/// <summary>
	/// Builds the window, and registers what needs the dock.
	/// </summary>
	Window = 300,

	/// <summary>
	/// Activates the language modules, which add their commands, settings and features. Menus a module creates come after the menus of the core.
	/// </summary>
	Modules = 400,

	/// <summary>
	/// Restores the tabs and the arrangement of the project; it needs the window and the language modules.
	/// </summary>
	Session = 500,

	/// <summary>
	/// Brings back unsaved text and starts the autosave; it runs after the tabs are restored.
	/// </summary>
	Drafts = 600
}

/// <summary>
/// Puts the steps of the studio in the order the host runs them.
/// </summary>
internal static class StudioSteps
{
	/// <summary>
	/// Orders startup steps by stage; the order inside a stage is the registration order.
	/// </summary>
	/// <param name="steps">The steps, in registration order.</param>
	/// <returns>The steps in the order the host runs them.</returns>
	public static IReadOnlyList<IStudioStartupStep> Order(IEnumerable<IStudioStartupStep> steps)
		=> [.. steps.OrderBy(static step => step.Stage)];

	/// <summary>
	/// Orders stop steps by stage; the order inside a stage is the registration order.
	/// </summary>
	/// <param name="steps">The steps, in registration order.</param>
	/// <returns>The steps in the order the host runs them.</returns>
	public static IReadOnlyList<IStudioStopStep> Order(IEnumerable<IStudioStopStep> steps)
		=> [.. steps.OrderBy(static step => step.Stage)];
}
