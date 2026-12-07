using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.StatusBar;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Theming.Wpf;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Palette;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Surfaces;
using TombLib.Workbench.Wpf.Input;
using TombLib.Workbench.Wpf.Palette;
using TombLib.Workbench.Wpf.Surfaces;
using TombLib.Workbench.Wpf.Theming;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// Builds the window of the studio: the key router, the command surface with its menu and toolbars, the docking presenter, the palette and the
/// status bar, in the order they need each other.
/// </summary>
/// <remarks>
/// <para>
/// The key bindings are created asynchronously (the override file is read once), so the window is built after that await; the host shows
/// it when the startup step that calls this has finished. Everything the factory creates for one window is owned by the returned view and
/// disposed with it.
/// </para>
/// </remarks>
internal sealed class WorkbenchFactory(
	WorkbenchKeyBindingsFactory keysFactory,
	CommandHost commands,
	ICommandTextProvider text,
	WorkbenchIconFactory icons,
	ILocalizationService localization,
	PaletteHost palette,
	DocumentSession documents,
	EditorContextMenus editorMenus,
	StudioPaneCatalog panes,
	StudioSurfaceHost surfaces,
	StudioLayoutService layouts,
	StatusBarService statusBar,
	ISettings settings,
	IUiDispatcher dispatcher,
	ILoggerFactory loggers,
	AppThemeService themes,
	StudioDockOptions? dockOptions = null,
	StudioShellHosting? shellHosting = null)
{
	private readonly bool _isShellHosted = shellHosting?.IsShellHosted == true;

	/// <summary>
	/// The names of the toolbars, in the order they are laid out: the studio's own (back and forward come first in it) and the one of the active document's language.
	/// </summary>
	public static IReadOnlyList<string> ToolbarNames { get; } = ["Main", "Document"];

	/// <summary>
	/// Builds the window.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the wait for the key bindings.</param>
	/// <returns>The window, ready to be shown.</returns>
	public async Task<WorkbenchView> CreateAsync(CancellationToken cancellationToken)
	{
		WorkbenchKeyBindings keys = await keysFactory.GetAsync(cancellationToken).ConfigureAwait(true);

		// The Nickelony controls read the keys that the bridge maps onto the DarkUI palette, so it is registered (once for the theme service of the application) before the first one is created.
		NickelonyThemeBridge.EnsureRegistered(themes);

		var router = new WorkbenchKeyRouter(keys);
		var surface = new WorkbenchSurface(commands, keys, text, dispatcher: dispatcher);
		// The build button of the main toolbar shows its text beside the icon, as the WinForms toolbar does.
		var emitter = new WorkbenchSurfaceEmitter(surface, icons, new Dictionary<string, string> { [StudioCommandIds.BuildRun] = "~TombIDE.Commands.build.run" });

		// The panes that are created from now on take their toolbars and menus of catalog commands from the surface of this window.
		surfaces.Attach(emitter);

		// The text editors show the context menu of the surface: the entries are commands, so the menu and the palette cannot differ.
		editorMenus.Attach(emitter.CreateContextMenu);

		// A press on the header of a tab makes it the active one first, so the commands of its menu act on the tab that was pressed.
		var dock = new StudioDock(
			documents,
			panes,
			router,
			dispatcher,
			loggers.CreateLogger<StudioDock>(),
			tab =>
			{
				documents.Layout.Activate(tab);

				return emitter.CreateContextMenu(static () => TabCommands.ContextMenu);
			},
			dockOptions?.EnableKeyboardInterop);

		// The layouts apply to this dock from now on.
		layouts.Attach(dock);

		Menu menu = emitter.CreateMenu();
		ToolBarTray toolbars = emitter.CreateToolbarTray([.. ToolbarNames]);
		var statusBarView = new StatusBarView(statusBar);

		// A studio of the new TombIDE has neither the box nor the popup: the title bar of the shell has the one Command Center, and the palette commands open it.
		if (_isShellHosted)
		{
			var shellView = new WorkbenchView(new WorkbenchViewModel(settings, dispatcher), menu, toolbars, dock, statusBarView, [surface, router, dock]);

			_ = router.Attach(shellView);

			return shellView;
		}

		// The command center of the toolbar row opens the files palette through its command, as Ctrl+P does, and shows the keys that are bound now.
		var commandCenter = new CommandCenterBox(
			localization["~TombIDE.CommandCenter.Placeholder"],
			() => commands.Start(PaletteModes.Files.CommandId),
			() => keys.GetDisplayText(PaletteModes.Files.CommandId),
			() => localization.Format("~TombIDE.CommandCenter.Tooltip", keys.GetDisplayText(PaletteModes.Files.CommandId), keys.GetDisplayText(PaletteModes.Commands.CommandId)));

		var commandCenterRefresh = new CommandCenterRefresh(keys, commandCenter);

		var view = new WorkbenchView(
			new WorkbenchViewModel(settings, dispatcher),
			menu,
			toolbars,
			dock,
			statusBarView,
			[surface, router, dock, commandCenterRefresh],
			commandCenter);

		// The router serves the whole window; the floating windows are served by the dock. The palette hangs from the window.
		_ = router.Attach(view);

		view.AttachPalette(new WorkbenchPalettePresenter(palette, view));

		return view;
	}
}
