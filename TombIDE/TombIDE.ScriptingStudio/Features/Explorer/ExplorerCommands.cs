using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Commands.Surface;
using Nickelony.Toolkit.TreeList;
using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Features.Explorer;

/// <summary>
/// The commands of the File Explorer (plan T29): the buttons of its toolbar and the entries of its context menu, all in the catalog, so the palette lists them
/// and the keys can be rebound.
/// </summary>
/// <remarks>
/// <para>
/// The toolbar is the one named <see cref="ToolbarName"/>: New File, New Folder, Refresh, Collapse All, Reveal Active File, Show All Files (a toggle) and Open
/// Containing Folder, in that order. The context menu starts with View Code and View Designer, which show for a file that has a designer, and adds rename, delete, cut, copy, paste and the undo of the explorer. The keys inside the tree (F2,
/// Delete, Ctrl+X, Ctrl+C, Ctrl+V, Ctrl+Z and Ctrl+Y) belong to the tree itself and need no chord of the catalog.
/// </para>
/// <para>
/// A project-scoped slice: a startup step that registers its commands and disposes the handle with the scope.
/// </para>
/// </remarks>
internal sealed class ExplorerCommands(CommandHost host, ExplorerViewModel explorer, DocumentSession documents, StudioLayoutService layouts, ILocalizationService localization, IUiDispatcher dispatcher) : IStudioStartupStep, IDisposable
{
	/// <summary>
	/// The name of the toolbar of the pane.
	/// </summary>
	public const string ToolbarName = "Explorer";

	private static readonly string?[] s_menu =
	[
		StudioCommandIds.ExplorerViewCode,
		StudioCommandIds.ExplorerViewDesigner,
		null,
		StudioCommandIds.ExplorerNewFile,
		StudioCommandIds.ExplorerNewFolder,
		null,
		StudioCommandIds.ExplorerRename,
		StudioCommandIds.ExplorerDelete,
		null,
		StudioCommandIds.ExplorerCut,
		StudioCommandIds.ExplorerCopy,
		StudioCommandIds.ExplorerPaste,
		null,
		StudioCommandIds.ExplorerUndo,
		StudioCommandIds.ExplorerRedo,
		null,
		StudioCommandIds.ExplorerRefresh,
		StudioCommandIds.ExplorerCollapseAll,
		StudioCommandIds.ExplorerShowAllFiles,
		null,
		StudioCommandIds.ExplorerRevealActiveFile,
		StudioCommandIds.ExplorerOpenContainingFolder
	];

	/// <summary>
	/// Gets the entries of the context menu of the tree.
	/// </summary>
	public static IReadOnlyList<ContextMenuEntry> ContextMenu { get; } = [.. s_menu.Select(static id => id is null ? ContextMenuEntry.Separator : ContextMenuEntry.ForCommand(id))];

	/// <summary>
	/// Gets the ids of the commands of the pane.
	/// </summary>
	public static IReadOnlyList<string> CommandIds { get; } = [.. s_menu.OfType<string>()];

	private readonly UndoHistory _history = explorer.Operations.Service.History;

	private IDisposable? _registration;
	private bool _isDisposed;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.explorer", CreateCommands());

		explorer.Controller.StateChanged += HandleStateChanged;
		explorer.PropertyChanged += HandleExplorerChanged;
		explorer.ShowRequested += HandleShowRequested;
		documents.DesignerAnswersChanged += HandleDesignerAnswersChanged;
		_history.Changed += HandleHistoryChanged;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		explorer.Controller.StateChanged -= HandleStateChanged;
		explorer.PropertyChanged -= HandleExplorerChanged;
		explorer.ShowRequested -= HandleShowRequested;
		documents.DesignerAnswersChanged -= HandleDesignerAnswersChanged;
		_history.Changed -= HandleHistoryChanged;

		_registration?.Dispose();
	}

	private void HandleStateChanged(object? sender, EventArgs e)
		=> host.RaiseCommandStateChanged();

	// A file that the explorer asked about is read in the background; when its answer is there, the entries of the menu ask again.
	private void HandleDesignerAnswersChanged(object? sender, EventArgs e)
	{
		host.RaiseCommandStateChanged(StudioCommandIds.ExplorerViewCode);
		host.RaiseCommandStateChanged(StudioCommandIds.ExplorerViewDesigner);
	}

	private void HandleExplorerChanged(object? sender, PropertyChangedEventArgs e)
		=> host.RaiseCommandStateChanged(StudioCommandIds.ExplorerShowAllFiles);

	// A file operation records its undo entry on a pool thread, so the availability is refreshed on the UI thread.
	private void HandleHistoryChanged(object? sender, EventArgs e)
	{
		dispatcher.Post(() =>
		{
			if (_isDisposed)
				return;

			host.RaiseCommandStateChanged(StudioCommandIds.ExplorerUndo);
			host.RaiseCommandStateChanged(StudioCommandIds.ExplorerRedo);
		});
	}

	private void HandleShowRequested(object? sender, EventArgs e)
	{
		// The box of a new file or folder takes the focus itself, so the pane is shown and brought to the front and the focus is left alone.
		if (layouts.Dock is not { } dock)
			return;

		if (!dock.Presenter.IsPanelVisible(StudioPaneIds.Explorer))
			dock.Presenter.ShowPanel(StudioPaneIds.Explorer);

		_ = dock.SelectPane(StudioPaneIds.Explorer);
	}

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return Toolbar(Create(StudioCommandIds.ExplorerNewFile, () => explorer.BeginCreateAsync(isFolder: false)), "General/create_new", beginsGroup: false);
		yield return Toolbar(Create(StudioCommandIds.ExplorerNewFolder, () => explorer.BeginCreateAsync(isFolder: true)), "General/new-folder", beginsGroup: false);
		yield return Toolbar(Create(StudioCommandIds.ExplorerRefresh, () => Run(explorer.Refresh)), "Actions/refresh", beginsGroup: true);
		yield return Toolbar(Create(StudioCommandIds.ExplorerCollapseAll, () => Run(explorer.CollapseAll)), "General/collapse-all", beginsGroup: false);

		yield return Toolbar(
			Create(StudioCommandIds.ExplorerRevealActiveFile, RevealAsync)
				.WithAvailability(() => explorer.ActiveFilePath is null ? localization["~TombIDE.Explorer.NoActiveFile"] : null),
			"General/target",
			beginsGroup: true);

		yield return Toolbar(
			Create(StudioCommandIds.ExplorerShowAllFiles, () => Run(() => explorer.ShowAllFiles = !explorer.ShowAllFiles)).WithChecked(() => explorer.ShowAllFiles),
			"General/Invisible",
			beginsGroup: false);

		yield return Create(StudioCommandIds.ExplorerOpenProjectFolder, () => Run(explorer.OpenProjectFolder));

		yield return Toolbar(
			Create(StudioCommandIds.ExplorerOpenContainingFolder, () => Run(() => explorer.OpenContainingFolder()))
				.WithAvailability(() => explorer.SelectedPath is null && explorer.ActiveFilePath is null ? localization["~TombIDE.Explorer.NothingSelected"] : null),
			"General/folder",
			beginsGroup: false);

		// The two views of a file that has a designer (the string table of a language file); a file that has none shows neither entry.
		yield return Create(StudioCommandIds.ExplorerViewCode, () => ViewAsync(path => documents.ViewCodeAsync(path))).WithIcon("Misc/ide-script").WithSupport(SelectedFileHasDesigner);
		yield return Create(StudioCommandIds.ExplorerViewDesigner, () => ViewAsync(path => documents.ViewDesignerAsync(path))).WithIcon("General/Multiline-text").WithSupport(SelectedFileHasDesigner);

		yield return Create(StudioCommandIds.ExplorerRename, () => Run(() => explorer.BeginRename())).WithIcon("General/edit").WithAvailability(NeedsSelection);
		yield return Create(StudioCommandIds.ExplorerDelete, () => explorer.DeleteSelectedAsync(), CommandKind.Interactive).WithIcon("General/trash").WithAvailability(NeedsSelection);
		yield return Create(StudioCommandIds.ExplorerCut, () => explorer.RunClipboardAsync(TreeListClipboardKind.Cut)).WithIcon("Actions/cut").WithAvailability(NeedsSelection);
		yield return Create(StudioCommandIds.ExplorerCopy, () => explorer.RunClipboardAsync(TreeListClipboardKind.Copy)).WithIcon("General/copy").WithAvailability(NeedsSelection);
		yield return Create(StudioCommandIds.ExplorerPaste, () => explorer.RunClipboardAsync(TreeListClipboardKind.Paste), CommandKind.Interactive).WithIcon("General/paste");

		yield return Create(StudioCommandIds.ExplorerUndo, () => UndoAsync(redo: false), CommandKind.Interactive)
			.WithIcon("General/undo")
			.WithAvailability(() => _history.CanUndo ? null : localization["~TombIDE.Explorer.NothingToUndo"]);

		yield return Create(StudioCommandIds.ExplorerRedo, () => UndoAsync(redo: true), CommandKind.Interactive)
			.WithIcon("General/redo")
			.WithAvailability(() => _history.CanRedo ? null : localization["~TombIDE.Explorer.NothingToRedo"]);
	}

	private static CommandDescriptor Toolbar(CommandDescriptor descriptor, string icon, bool beginsGroup)
		=> descriptor.WithToolbarPlacement(ToolbarName, beginsGroup).WithIcon(icon);

	private static CommandDescriptor Create(string id, Func<Task> run, CommandKind kind = CommandKind.Action)
		=> CommandDescriptor.CreateWithoutResult(id, kind, (_, _) => run());

	// The command that reveals the file of the active tab moves the focus into the pane, as every command that shows a pane does.
	private async Task RevealAsync()
	{
		if (await explorer.RevealActiveFileAsync().ConfigureAwait(true) && layouts.Dock is { } dock)
			dock.FocusPane(StudioPaneIds.Explorer);
	}

	private static Task Run(Action action)
	{
		action();

		return Task.CompletedTask;
	}

	private bool SelectedFileHasDesigner()
		=> explorer.SelectedPath is { } path && File.Exists(path) && documents.FindDesigner(path) is not null;

	private async Task ViewAsync(Func<string, Task> view)
	{
		if (explorer.SelectedPath is { } path && File.Exists(path))
			await view(path).ConfigureAwait(true);
	}

	private string? NeedsSelection()
		=> explorer.SelectedPath is null ? localization["~TombIDE.Explorer.NothingSelected"] : null;

	private async Task UndoAsync(bool redo)
	{
		UndoResult result = await (redo ? explorer.RedoAsync() : explorer.UndoAsync()).ConfigureAwait(true);

		if (result.Outcome is UndoOutcome.Refused or UndoOutcome.Failed && result.Message is { } message)
			await explorer.Operations.ShowMessageAsync(message).ConfigureAwait(true);
	}
}
