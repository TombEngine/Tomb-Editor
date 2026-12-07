using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Results;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Features.FindInFiles;

/// <summary>
/// The commands of the search over the files (plan phase 7): Find in Files and Replace in Files open the pane on the find box, seeded with the selection of the
/// editor, and are in the Edit menu and the palette.
/// </summary>
internal sealed class SearchCommands(CommandHost host, FindInFilesViewModel search, DocumentSession documents, StudioLayoutService layouts, ResultNavigator results, ILocalizationService localization) : IStudioStartupStep, IDisposable
{
	private IDisposable? _registration;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.search", CreateCommands());

		results.Changed += HandleResultsChanged;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		results.Changed -= HandleResultsChanged;

		_registration?.Dispose();
	}

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.SearchFindInFiles, CommandKind.Action, (_, _) => Open(replace: false))
			.WithMenuPlacement("Edit", beginsGroup: true)
			.WithIcon("General/search");

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.SearchReplaceInFiles, CommandKind.Action, (_, _) => Open(replace: true))
			.WithMenuPlacement("Edit")
			.WithIcon("General/Find-and-replace");

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.SearchNextResult, CommandKind.Action, (_, _) => Run(results.Next))
			.WithMenuPlacement("Edit")
			.WithIcon("General/ArrowDown")
			.WithAvailability(Availability);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.SearchPreviousResult, CommandKind.Action, (_, _) => Run(results.Previous))
			.WithMenuPlacement("Edit")
			.WithIcon("General/ArrowUp")
			.WithAvailability(Availability);
	}

	private static Task Run(Action action)
	{
		action();

		return Task.CompletedTask;
	}

	// When the results do not take the keys the command is unavailable and the key is left unhandled, so F4 reaches the host and launches the game.
	private string? Availability()
		=> results.TakesTheResultKeys ? null : localization["~TombIDE.FindInFiles.NoResultToGoTo"];

	// Only these two commands depend on the results.
	private void HandleResultsChanged(object? sender, EventArgs e)
	{
		host.RaiseCommandStateChanged(StudioCommandIds.SearchNextResult);
		host.RaiseCommandStateChanged(StudioCommandIds.SearchPreviousResult);
	}

	private Task Open(bool replace)
	{
		// The pane is shown and selected (it can be a tab behind the Problems) and takes the focus; the view then puts the focus on the box and selects its text.
		if (layouts.Dock is { } dock)
			dock.ShowAndFocusPane(StudioPaneIds.FindInFiles);

		string? selected = documents.ActiveView?.Editor.SelectedText;

		search.Begin(selected, replace);

		return Task.CompletedTask;
	}
}
