using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Editing;

/// <summary>
/// The editing commands of the quality-of-life slice that act on the active editor (owner feedback 2): go to the matching bracket, and the line commands and the toggles of the
/// view that the later steps add. Every command is unavailable, with the reason, while no editor is active.
/// </summary>
/// <remarks>
/// A project-scoped startup step that registers its commands and disposes the handle with the scope. The keys are declared up front by <see cref="EditorKeyBindings"/>.
/// </remarks>
internal sealed class EditorFeatureCommands(CommandHost host, DocumentSession documents, ILocalizationService localization) : IStudioStartupStep, IDisposable
{
	private const string EditMenu = "Edit";

	private IDisposable? _registration;
	private bool _isDisposed;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.editorFeatures", CreateCommands());

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_registration?.Dispose();
	}

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return Create(EditorCommandIds.EditGoToBracket, view => _ = view.MoveToMatchingBracket(), beginsGroup: true);
	}

	private CommandDescriptor Create(string id, Action<ScriptEditorView> run, bool beginsGroup = false)
		=> CommandDescriptor
			.CreateWithoutResult(id, CommandKind.Action, (_, _) => Run(run))
			.WithMenuPlacement(EditMenu, beginsGroup)
			.WithAvailability(NoEditorReason);

	private Task Run(Action<ScriptEditorView> action)
	{
		if (documents.ActiveView is { } view)
			action(view);

		return Task.CompletedTask;
	}

	private string? NoEditorReason()
		=> documents.ActiveView is null ? localization["~TombIDE.Edit.NoEditor"] : null;
}
