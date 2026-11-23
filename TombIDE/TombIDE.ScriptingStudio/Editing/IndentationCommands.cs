using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.StatusBar;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Editing;

/// <summary>
/// The indentation commands of the Document menu (owner feedback 2): Indent Using Spaces, Indent Using Tabs, Change Tab Size, Detect Indentation from Content, and the
/// two conversions. The indentation item of the status bar offers the same entries; the commands make them reachable from the palette and from a key the user binds.
/// </summary>
/// <remarks>
/// Every command acts on the active editor and is unavailable, with the reason, while there is none. Change Tab Size opens the list of sizes above the status bar item,
/// because the size is the one entry that needs an answer.
/// </remarks>
internal sealed class IndentationCommands(
	CommandHost host,
	DocumentSession documents,
	IndentationService indentation,
	IndentationStatusContributor statusItem,
	ILocalizationService localization) : IStudioStartupStep, IDisposable
{
	private const string DocumentMenu = "Document";

	private IDisposable? _registration;
	private bool _isDisposed;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.indentation", CreateCommands());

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
		yield return Create(EditorCommandIds.DocumentIndentUsingSpaces, view => indentation.Use(view, insertSpaces: true, view.Indentation.Size), beginsGroup: true);
		yield return Create(EditorCommandIds.DocumentIndentUsingTabs, view => indentation.Use(view, insertSpaces: false, view.Indentation.Size));
		yield return Create(EditorCommandIds.DocumentChangeTabSize, _ => statusItem.ShowSizeMenu());
		yield return Create(EditorCommandIds.DocumentDetectIndentation, indentation.Detect);
		yield return Create(EditorCommandIds.DocumentConvertIndentationToSpaces, view => _ = indentation.ConvertToSpaces(view));
		yield return Create(EditorCommandIds.DocumentConvertIndentationToTabs, view => _ = indentation.ConvertToTabs(view));
	}

	private CommandDescriptor Create(string id, Action<ScriptEditorView> run, bool beginsGroup = false)
		=> CommandDescriptor
			.CreateWithoutResult(id, CommandKind.Action, (_, _) => Run(run))
			.WithMenuPlacement(DocumentMenu, beginsGroup)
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
