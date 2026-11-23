using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Features.FindInFiles;

/// <summary>
/// The commands of the search over the files (plan phase 7): Find in Files and Replace in Files open the pane on the find box, seeded with the selection of the
/// editor, and are in the Edit menu and the palette.
/// </summary>
internal sealed class SearchCommands(CommandHost host, FindInFilesViewModel search, DocumentSession documents, StudioLayoutService layouts) : IStudioStartupStep, IDisposable
{
	private IDisposable? _registration;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.search", CreateCommands());

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
		=> _registration?.Dispose();

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.SearchFindInFiles, CommandKind.Action, (_, _) => Open(replace: false))
			.WithMenuPlacement("Edit", beginsGroup: true);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.SearchReplaceInFiles, CommandKind.Action, (_, _) => Open(replace: true))
			.WithMenuPlacement("Edit");
	}

	private Task Open(bool replace)
	{
		if (layouts.Dock is { } dock)
			dock.Presenter.ShowPanel(StudioPaneIds.FindInFiles);

		string? selected = documents.ActiveView?.Editor.SelectedText;

		search.Begin(selected, replace);

		return Task.CompletedTask;
	}
}
