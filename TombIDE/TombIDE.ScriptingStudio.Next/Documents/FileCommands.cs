using Nickelony.CodeKit.Documents.Views.Layout;
using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// The commands that save and close the document of the active tab (plan T47f, parity inventory 1a and 1d).
/// </summary>
/// <remarks>
/// <para>
/// Save is the save of the user: it publishes what the editors typed, writes the file in the format the document was read in, asks first when the
/// text holds a character the file cannot store, and offers to try again when the write fails (<see cref="DocumentCloseConfirmation.SaveUntilDoneAsync"/>).
/// It is available while the document has unsaved text, as WinForms enabled its Save item only for a changed document. Close closes the active tab and asks
/// about unsaved text when it is the last tab of its document; Close All closes every unpinned tab. Both are interactive, because they may ask.
/// </para>
/// <para>
/// A project-scoped slice: a startup step that registers its commands and disposes the handle with the scope. The menus and keys of the file commands are
/// placed by the core commands.
/// </para>
/// </remarks>
internal sealed class FileCommands(CommandHost host, DocumentSession documents, DocumentCloseConfirmation confirmation, ILocalizationService localization) : IStudioStartupStep, IDisposable
{
	private IDisposable? _registration;
	private bool _isDisposed;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.files", CreateCommands());

		documents.Layout.Changed += HandleChanged;
		documents.Coordinator.AttachedDocumentChanged += HandleDocumentChanged;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		documents.Layout.Changed -= HandleChanged;
		documents.Coordinator.AttachedDocumentChanged -= HandleDocumentChanged;
		_registration?.Dispose();
	}

	private void HandleChanged(object? sender, EventArgs e)
		=> host.RaiseStateChanged();

	private void HandleDocumentChanged(object? sender, Nickelony.CodeKit.Documents.Views.Coordination.AttachedDocumentChangedEventArgs e)
		=> host.RaiseStateChanged(StudioCommandIds.FileSave);

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.FileSave, CommandKind.Interactive, async (_, cancellationToken) => await SaveAsync(cancellationToken).ConfigureAwait(true))
			.WithAvailability(SaveReason);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.FileClose, CommandKind.Interactive, async (_, _) => await CloseActiveAsync().ConfigureAwait(true))
			.WithAvailability(NoTabReason);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.FileCloseAll, CommandKind.Interactive, async (_, _) => _ = await documents.Closer.CloseAllAsync().ConfigureAwait(true))
			.WithAvailability(NoTabReason);
	}

	private async Task SaveAsync(CancellationToken cancellationToken)
	{
		if (documents.ActiveView?.DocumentUri is { } documentUri)
			_ = await confirmation.SaveUntilDoneAsync(documents, documentUri, cancellationToken).ConfigureAwait(true);
	}

	private async Task CloseActiveAsync()
	{
		if (documents.Layout.ActiveTab is { } tab)
			_ = await documents.Closer.CloseAsync(tab).ConfigureAwait(true);
	}

	private string? SaveReason()
		=> documents.ActiveView?.DocumentUri is { } documentUri && documents.IsModified(documentUri) ? null : localization["~TombIDE.Files.NothingToSave"];

	private string? NoTabReason()
		=> documents.Layout.ActiveTab is null ? localization["~TombIDE.Tabs.NoTab"] : null;
}
