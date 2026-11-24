using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// The View menu entries that show and hide the panes (plan T15; parity inventory 1a: Content Explorer, File Explorer, Reference Browser, Compiler Logs,
/// Search Results).
/// </summary>
/// <remarks>
/// <para>
/// One checkable command for each pane of the catalog (<c>view.pane.&lt;id&gt;</c>, titled with the title of the pane): checked while the pane is
/// visible, and a click shows or hides it. The check follows every change of the arrangement, whoever made it (the close button of a pane, a layout switch).
/// </para>
/// <para>
/// A project-scoped slice: a startup step that runs after the window is built (the dock exists) and registers its commands, and disposes the handle with the
/// scope.
/// </para>
/// </remarks>
internal sealed class PaneCommands(CommandHost host, StudioLayoutService layouts, StudioPaneHost panes, ScriptCatalogCapability catalogs, ILocalizationService localization) : IStudioStartupStep, IDisposable
{
	private IDisposable? _registration;
	private StudioDock? _dock;
	private bool _isDisposed;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Window;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_dock = layouts.Dock;

		// The panes of the language modules join the dock now that it exists.
		if (_dock is not null)
			panes.Attach(_dock);

		_registration = host.Register("studio.panes", CreateCommands());

		if (_dock is not null)
			_dock.ArrangementChanged += HandleArrangementChanged;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		if (_dock is not null)
			_dock.ArrangementChanged -= HandleArrangementChanged;

		_registration?.Dispose();
	}

	private void HandleArrangementChanged(object? sender, EventArgs e)
		=> host.RaiseStateChanged();

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		bool first = true;

		foreach (string id in StudioPaneIds.All)
		{
			string paneId = id;

			// A command whose context does not apply is not there at all, as in VS Code: a language that has no catalog shows no Script Catalog in the View menu and the palette (the
			// Outline takes its place in the layout).
			if (paneId == StudioPaneIds.ScriptCatalog && !catalogs.IsAvailable)
				continue;

			yield return CommandDescriptor
				.CreateWithoutResult(StudioCommandIds.ViewPanePrefix + paneId, CommandKind.Action, (_, _) => Toggle(paneId))
				.WithTitle(localization["~TombIDE.Panes." + paneId + ".Title"])
				.WithMenuPlacement("View", beginsGroup: first)
				.WithChecked(() => _dock?.Presenter.IsPanelVisible(paneId) == true)
				.WithAvailability(() => _dock is null ? localization["~TombIDE.Layouts.NotReady"] : null);

			first = false;
		}
	}

	private Task Toggle(string paneId)
	{
		if (_dock is { } dock)
		{
			if (dock.Presenter.IsPanelVisible(paneId))
				dock.Presenter.HidePanel(paneId);
			else
			{
				dock.Presenter.ShowPanel(paneId);

				// The command is what a person who works with the keyboard has to reach the pane: the pane that it shows takes the focus.
				dock.FocusPane(paneId);
			}

			// The check follows at once; a change the dock reports later (the close button of a pane) comes through the arrangement event.
			host.RaiseStateChanged();
		}

		return Task.CompletedTask;
	}
}
