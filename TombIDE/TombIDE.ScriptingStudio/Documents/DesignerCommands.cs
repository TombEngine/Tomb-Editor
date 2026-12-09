using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// The way between the two views of a file that has a designer: "View Code" shows the file in its text editor and "View Designer" shows it in its designer, each beside the other when the
/// other is open (owner feedback round 6, F84).
/// </summary>
/// <remarks>
/// <para>
/// The commands act on the active editor, so they are in the View menu and the context menu of a tab, and the palette lists them. A designer is any custom editor that a language
/// module registers (<see cref="DocumentSession.FindDesigner"/>), so a new designer gets both commands, and the buttons of <c>ViewSwitchButton</c>, without a line of its own. The
/// File Explorer has its own two (<see cref="StudioCommandIds.ExplorerViewCode"/>, <see cref="StudioCommandIds.ExplorerViewDesigner"/>) that act on the selected file.
/// </para>
/// <para>
/// There is no default key: Visual Studio Code gives "Reopen Editor With..." none, and a key of its own would take a chord from the editor. <see cref="DesignerKeyBindings"/> declares both
/// commands with no chord, so they are in the shortcut table and a user can bind one. The catalog and the key declarations both carry the ids of the string table commands of the
/// IrisScript module that these replace (<c>irisScript.viewCode</c>, <c>irisScript.openStringTable</c>) as former ids, so a command lookup or a key override saved under them still
/// finds the command.
/// </para>
/// </remarks>
internal sealed class DesignerCommands(CommandHost host, DocumentSession documents) : IStudioStartupStep, IDisposable
{
	private IDisposable? _registration;
	private bool _isDisposed;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.designers", CreateCommands());

		documents.Layout.Changed += HandleChanged;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		documents.Layout.Changed -= HandleChanged;
		_registration?.Dispose();
	}

	private void HandleChanged(object? sender, EventArgs e)
		=> host.RaiseCommandStateChanged();

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		// The two views of a file, each beside the other. View Code is for a designer in front, View Designer for a text editor in front whose file has one; either is hidden otherwise.
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.ViewCode, CommandKind.Action, (_, _) => ViewCodeAsync())
			.WithIcon("Misc/ide-script")
			.WithFormerIds("irisScript.viewCode")
			.WithSupport(() => documents.IsDesigner(documents.ActiveEditor));

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.ViewDesigner, CommandKind.Action, (_, _) => ViewDesignerAsync())
			.WithIcon("General/Multiline-text")
			.WithFormerIds("irisScript.openStringTable")
			.WithSupport(() => documents.ActiveView is { } view && documents.FindDesigner(view) is not null);
	}

	private async Task ViewCodeAsync()
	{
		if (documents.ActiveEditor is { DocumentUri.LocalPath: { } path })
			_ = await documents.ViewCodeAsync(path).ConfigureAwait(true);
	}

	private async Task ViewDesignerAsync()
	{
		if (documents.ActiveView is not { DocumentUri.LocalPath: { } path } view)
			return;

		// The designer opens on what the user sees, so the text that was typed a moment ago is published first.
		await view.DocumentView.PublishPendingEditsAsync().ConfigureAwait(true);
		_ = await documents.ViewDesignerAsync(path).ConfigureAwait(true);
	}
}

/// <summary>
/// The key declarations of the designer commands: no default chord, so both are in the shortcut table and a user can bind them. They carry the former ids, so an override saved under
/// one of them still binds the command.
/// </summary>
internal sealed class DesignerKeyBindings : IKeyBindingContributor
{
	/// <inheritdoc/>
	public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
	{
		yield return new WorkbenchKeyBinding(StudioCommandIds.ViewCode, KeyScope.Global, []) { FormerCommandIds = ["irisScript.viewCode"] };
		yield return new WorkbenchKeyBinding(StudioCommandIds.ViewDesigner, KeyScope.Global, []) { FormerCommandIds = ["irisScript.openStringTable"] };
	}
}
