using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// The File menu (plan T47f, parity inventory 1a and 1d): new, open, save, save as, save all, close, close all and exit.
/// </summary>
/// <remarks>
/// <para>
/// Save is the save of the user: it publishes what the editors typed, writes the file in the format the document was read in, asks first when the text holds
/// a character the file cannot store, and offers to try again when the write fails (<see cref="DocumentCloseConfirmation.SaveUntilDoneAsync"/>). It is
/// available while the document has unsaved text, as WinForms enabled its Save item only for a changed document. Save All saves every document with
/// unsaved text, one after the other, and stops when the user gives up on one. Save As asks for the new path with the Windows dialog and writes the
/// document there (the document and its tabs take the new file; a file that exists is refused, as WinForms refused it); New File asks for a name
/// (<see cref="NewFileService"/>); Open asks for any file. Close closes the active tab and asks about unsaved text when it is the last tab of its
/// document; Close All closes every unpinned tab. Exit asks the host to close TombIDE, which asks about every document with unsaved text.
/// </para>
/// <para>
/// A project-scoped slice: a startup step that registers its commands and disposes the handle with the scope. The default keys are declared by
/// <see cref="CoreKeyBindings"/>. The file commands are registered before the others of the studio, so the File menu comes first.
/// </para>
/// </remarks>
internal sealed class FileCommands(
	CommandHost host,
	DocumentSession documents,
	DocumentCloseConfirmation confirmation,
	NewFileService newFiles,
	IFileDialogs dialogs,
	ProjectScope scope,
	ILocalizationService localization) : IStudioStartupStep, IDisposable
{
	private const string Menu = "File";
	private const string Toolbar = "Main";

	private IDisposable? _registration;
	private bool _isDisposed;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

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
		=> host.RaiseCommandStateChanged();

	private void HandleDocumentChanged(object? sender, AttachedDocumentChangedEventArgs e)
	{
		host.RaiseCommandStateChanged(StudioCommandIds.FileSave);
		host.RaiseCommandStateChanged(StudioCommandIds.FileSaveAll);
	}

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.FileNew, CommandKind.Interactive, async (_, cancellationToken) => await newFiles.CreateAsync(cancellationToken).ConfigureAwait(true))
			.WithMenuPlacement(Menu)
			.WithToolbarPlacement(Toolbar, beginsGroup: true)
			.WithIcon("General/create_new");

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.FileOpen, CommandKind.Interactive, async (_, cancellationToken) => await OpenAsync(cancellationToken).ConfigureAwait(true))
			.WithMenuPlacement(Menu)
			.WithIcon("General/folder");

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.FileSave, CommandKind.Interactive, async (_, cancellationToken) => await SaveAsync(cancellationToken).ConfigureAwait(true))
			.WithMenuPlacement(Menu, beginsGroup: true)
			.WithToolbarPlacement(Toolbar, beginsGroup: true)
			.WithIcon("General/Save")
			.WithAvailability(SaveReason);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.FileSaveAs, CommandKind.Interactive, async (_, cancellationToken) => await SaveAsAsync(cancellationToken).ConfigureAwait(true))
			.WithMenuPlacement(Menu)
			.WithIcon("General/Save_As")
			.WithAvailability(NoFileReason);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.FileSaveAll, CommandKind.Interactive, async (_, cancellationToken) => await SaveAllAsync(cancellationToken).ConfigureAwait(true))
			.WithMenuPlacement(Menu)
			.WithToolbarPlacement(Toolbar)
			.WithIcon("General/SaveAll")
			.WithAvailability(() => documents.GetModifiedDocuments().Count > 0 ? null : localization["~TombIDE.Files.NothingToSave"]);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.FileClose, CommandKind.Interactive, async (_, _) => await CloseActiveAsync().ConfigureAwait(true))
			.WithMenuPlacement(Menu, beginsGroup: true)
			.WithIcon("General/close")
			.WithAvailability(CloseReason);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.FileCloseAll, CommandKind.Interactive, async (_, _) => _ = await documents.Closer.CloseAllAsync().ConfigureAwait(true))
			.WithMenuPlacement(Menu)
			.WithAvailability(NoTabReason);

		// The host closes TombIDE: it asks about the documents with unsaved text and closes the window, or keeps it open.
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.FileExit, CommandKind.Interactive, (_, _) =>
			{
				scope.RequestExit();

				return Task.CompletedTask;
			})
			.WithMenuPlacement(Menu, beginsGroup: true)
			.WithIcon("Misc/exit");
	}

	private async Task OpenAsync(CancellationToken cancellationToken)
	{
		string folder = documents.Layout.ActiveTab?.DocumentUri.LocalPath is { } active ? Path.GetDirectoryName(active) ?? scope.Source.ScriptFolder : scope.Source.ScriptFolder;

		if (dialogs.ChooseFileToOpen(folder, localization["~TombIDE.Files.OpenTitle"]) is { } path)
			_ = await documents.OpenAsync(path, cancellationToken: cancellationToken).ConfigureAwait(true);
	}

	private async Task SaveAsync(CancellationToken cancellationToken)
	{
		if (documents.ActiveEditor?.DocumentUri is { } documentUri)
			_ = await confirmation.SaveUntilDoneAsync(documents, documentUri, cancellationToken).ConfigureAwait(true);
	}

	private async Task SaveAllAsync(CancellationToken cancellationToken)
	{
		foreach (Nickelony.Toolkit.LocalPaths.DocumentUri documentUri in documents.GetModifiedDocuments())
		{
			// The user gave up on a file (cancelled the retry): the others are left unsaved, as they were.
			if (!await confirmation.SaveUntilDoneAsync(documents, documentUri, cancellationToken).ConfigureAwait(true))
				return;
		}
	}

	private async Task SaveAsAsync(CancellationToken cancellationToken)
	{
		if (documents.ActiveEditor?.DocumentUri is { } documentUri)
			_ = await confirmation.SaveAsAnotherFileAsync(documents, documentUri, cancellationToken).ConfigureAwait(true);
	}

	private async Task CloseActiveAsync()
	{
		// A pinned tab stays: the keyboard and the File menu do not close it (VS Code's preventPinnedEditorClose), the Close of the tab menu does.
		if (documents.Layout.ActiveTab is { IsPinned: false } tab)
			_ = await documents.Closer.CloseAsync(tab).ConfigureAwait(true);
	}

	private string? CloseReason()
		=> documents.Layout.ActiveTab is { IsPinned: true } ? localization["~TombIDE.Tabs.PinnedClose"] : NoTabReason();

	private string? SaveReason()
		=> documents.ActiveEditor?.DocumentUri is { } documentUri && documents.IsModified(documentUri) ? null : localization["~TombIDE.Files.NothingToSave"];

	private string? NoFileReason()
		=> documents.ActiveEditor?.DocumentUri?.LocalPath is null ? localization["~TombIDE.Tabs.NoFile"] : null;

	private string? NoTabReason()
		=> documents.Layout.ActiveTab is null ? localization["~TombIDE.Tabs.NoTab"] : null;
}
