using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.Modal;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// The questions of the documents slice, asked through the message box service of the workbench: what becomes of unsaved text, whether to
/// try a failed save again, and whether to apply an edit that its source wants confirmed.
/// </summary>
/// <remarks>
/// Every question is awaited, so none needs a nested message pump (plan T40). A question that is cancelled or closed answers the safe way:
/// the unsaved text is kept.
/// </remarks>
internal sealed class DocumentPrompts(IMessageBoxService messages, ILocalizationService localization)
{
	/// <summary>
	/// Asks whether to save the changes of a document: Yes saves, No drops them, Cancel keeps everything as it is.
	/// </summary>
	/// <param name="title">The name of the document, as its tab shows it.</param>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns>The answer; Cancel when the question was closed.</returns>
	public async Task<MessageBoxOutcome> AskSaveChangesAsync(string title, CancellationToken cancellationToken)
	{
		MessageBoxOutcome answer = await messages
			.ShowAsync(
				localization.Format("~TombIDE.Documents.SaveChangesPrompt", title),
				localization["~TombIDE.Documents.SaveChangesCaption"],
				MessageBoxButtons.YesNoCancel,
				MessageBoxIcon.Warning,
				MessageBoxDefaultButton.Button1,
				cancellationToken)
			.ConfigureAwait(true);

		return answer is MessageBoxOutcome.Yes or MessageBoxOutcome.No ? answer : MessageBoxOutcome.Cancel;
	}

	/// <summary>
	/// Tells the user that a save failed and asks whether to try again (as WinForms did: Retry or Cancel).
	/// </summary>
	/// <param name="title">The name of the document.</param>
	/// <param name="reason">Why the file could not be written.</param>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns><see langword="true"/> to try again; <see langword="false"/> when the user cancelled.</returns>
	public async Task<bool> AskRetrySaveAsync(string title, string? reason, CancellationToken cancellationToken)
	{
		MessageBoxOutcome answer = await messages
			.ShowAsync(
				localization.Format("~TombIDE.Documents.SaveFailedPrompt", title, reason ?? string.Empty),
				localization["~TombIDE.Documents.SaveFailedCaption"],
				MessageBoxButtons.RetryCancel,
				MessageBoxIcon.Error,
				MessageBoxDefaultButton.Button1,
				cancellationToken)
			.ConfigureAwait(true);

		return answer == MessageBoxOutcome.Retry;
	}

	/// <summary>
	/// Asks what should win when the file of a document with unsaved text was changed by another program.
	/// </summary>
	/// <param name="title">The name of the document.</param>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns>
	/// <see cref="DocumentConflictResolutionMode.ResolveWithDisk"/> to reload the file and drop the unsaved text,
	/// <see cref="DocumentConflictResolutionMode.ResolveWithLogical"/> to keep the unsaved text and overwrite the file with it, or
	/// <see langword="null"/> to decide later (nothing changes; the default, and the answer of a closed question).
	/// </returns>
	public async Task<DocumentConflictResolutionMode?> AskExternalChangeAsync(string title, CancellationToken cancellationToken)
	{
		ExternalChangeChoice choice = await messages
			.ShowAsync(
				localization.Format("~TombIDE.Documents.ExternalChangePrompt", title),
				localization["~TombIDE.Documents.ExternalChangeCaption"],
				MessageBoxIcon.Warning,
				[
					new MessageBoxButton<ExternalChangeChoice>(localization["~TombIDE.Documents.ReloadFromDisk"], ExternalChangeChoice.ReloadFromDisk),
					new MessageBoxButton<ExternalChangeChoice>(localization["~TombIDE.Documents.KeepMine"], ExternalChangeChoice.KeepMine),
					new MessageBoxButton<ExternalChangeChoice>(localization["~TombIDE.Documents.DecideLater"], ExternalChangeChoice.DecideLater, ModalButtonRoles.Default | ModalButtonRoles.Cancel)
				],
				cancellationToken)
			.ConfigureAwait(true);

		return choice switch
		{
			ExternalChangeChoice.ReloadFromDisk => DocumentConflictResolutionMode.ResolveWithDisk,
			ExternalChangeChoice.KeepMine => DocumentConflictResolutionMode.ResolveWithLogical,
			_ => null
		};
	}

	/// <summary>
	/// Asks what should win where the text of an editor that holds unsaved typing overlaps a change that another writer made to the same lines (a second editor of the
	/// document, an edit of a tool); the rest of both changes stays.
	/// </summary>
	/// <param name="title">The name of the document.</param>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns>The choice; <see cref="ViewConflictChoice.DecideLater"/> (the default, and the answer of a closed question) leaves the typed text where it is, unpublished.</returns>
	public async Task<ViewConflictChoice> AskViewConflictAsync(string title, CancellationToken cancellationToken)
	{
		ViewConflictChoice choice = await messages
			.ShowAsync(
				localization.Format("~TombIDE.Documents.ViewConflictPrompt", title),
				localization["~TombIDE.Documents.ViewConflictCaption"],
				MessageBoxIcon.Warning,
				[
					new MessageBoxButton<ViewConflictChoice>(localization["~TombIDE.Documents.KeepMine"], ViewConflictChoice.KeepMine),
					new MessageBoxButton<ViewConflictChoice>(localization["~TombIDE.Documents.UseOtherVersion"], ViewConflictChoice.UseOther),
					new MessageBoxButton<ViewConflictChoice>(localization["~TombIDE.Documents.DecideLater"], ViewConflictChoice.DecideLater, ModalButtonRoles.Default | ModalButtonRoles.Cancel)
				],
				cancellationToken)
			.ConfigureAwait(true);

		return choice;
	}

	/// <summary>
	/// Asks what to do with a save that found the file changed by another program (a change the watcher did not settle: "Decide later", a missed event).
	/// </summary>
	/// <param name="title">The name of the document.</param>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns>The choice; <see cref="SaveConflictChoice.Cancel"/> (the default, and the answer of a closed question) keeps the text and the file as they are.</returns>
	public async Task<SaveConflictChoice> AskSaveConflictAsync(string title, CancellationToken cancellationToken)
	{
		SaveConflictChoice choice = await messages
			.ShowAsync(
				localization.Format("~TombIDE.Documents.SaveConflictPrompt", title),
				localization["~TombIDE.Documents.ExternalChangeCaption"],
				MessageBoxIcon.Warning,
				[
					new MessageBoxButton<SaveConflictChoice>(localization["~TombIDE.Documents.OverwriteFile"], SaveConflictChoice.Overwrite),
					new MessageBoxButton<SaveConflictChoice>(localization["~TombIDE.Documents.ReloadFromDisk"], SaveConflictChoice.Reload),
					new MessageBoxButton<SaveConflictChoice>(localization["~TombIDE.Documents.SaveAsAnotherFile"], SaveConflictChoice.SaveAs),
					new MessageBoxButton<SaveConflictChoice>(localization["~TombIDE.Documents.CancelSave"], SaveConflictChoice.Cancel, ModalButtonRoles.Default | ModalButtonRoles.Cancel)
				],
				cancellationToken)
			.ConfigureAwait(true);

		return choice;
	}

	/// <summary>
	/// Asks what should win for a document whose unsaved text was restored from a draft over a file that another program changed meanwhile.
	/// </summary>
	/// <param name="title">The name of the document.</param>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns><see langword="true"/> to keep the restored text (the default, and the answer of a closed question); <see langword="false"/> to reload the file and drop it.</returns>
	public async Task<bool> AskRestoredDraftAsync(string title, CancellationToken cancellationToken)
	{
		ExternalChangeChoice choice = await messages
			.ShowAsync(
				localization.Format("~TombIDE.Documents.RestoredDraftChangedPrompt", title),
				localization["~TombIDE.Documents.RestoredDraftChangedCaption"],
				MessageBoxIcon.Warning,
				[
					new MessageBoxButton<ExternalChangeChoice>(localization["~TombIDE.Documents.KeepMine"], ExternalChangeChoice.KeepMine, ModalButtonRoles.Default | ModalButtonRoles.Cancel),
					new MessageBoxButton<ExternalChangeChoice>(localization["~TombIDE.Documents.ReloadFromDisk"], ExternalChangeChoice.ReloadFromDisk)
				],
				cancellationToken)
			.ConfigureAwait(true);

		return choice != ExternalChangeChoice.ReloadFromDisk;
	}

	/// <summary>
	/// Tells the user that a text holds a character that its file cannot store, and asks whether to keep the text by saving the file as UTF-8 with a
	/// byte-order mark (owner decision, 2026-11-22). A file that the game reads (Windows-1252) names the game requirement.
	/// </summary>
	/// <param name="title">The name of the document.</param>
	/// <param name="character">The character and where it stands.</param>
	/// <param name="encodingName">The encoding of the file.</param>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns><see langword="true"/> to save the file as UTF-8 with a byte-order mark; <see langword="false"/> to cancel (the default, and the answer of a closed question), which leaves the file as it is.</returns>
	public async Task<bool> AskSaveAsUtf8Async(string title, UnencodableCharacter character, string encodingName, CancellationToken cancellationToken)
	{
		string key = encodingName == "Windows-1252" ? "~TombIDE.Documents.UnencodableGamePrompt" : "~TombIDE.Documents.UnencodablePrompt";

		ExternalChangeChoice choice = await messages
			.ShowAsync(
				localization.Format(key, title, character.Text, character.Line, character.Column, encodingName),
				localization["~TombIDE.Documents.UnencodableCaption"],
				MessageBoxIcon.Warning,
				[
					new MessageBoxButton<ExternalChangeChoice>(localization["~TombIDE.Documents.CancelSave"], ExternalChangeChoice.DecideLater, ModalButtonRoles.Default | ModalButtonRoles.Cancel),
					new MessageBoxButton<ExternalChangeChoice>(localization["~TombIDE.Documents.SaveAsUtf8Bom"], ExternalChangeChoice.KeepMine)
				],
				cancellationToken)
			.ConfigureAwait(true);

		return choice == ExternalChangeChoice.KeepMine;
	}

	/// <summary>
	/// Tells the user that a file with unsaved changes cannot be read again with another encoding until they are settled, and asks what to do with them.
	/// </summary>
	/// <param name="title">The name of the document.</param>
	/// <param name="encodingName">The encoding the file is to be read with.</param>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns>Yes to save the changes first, No to drop them, Cancel to keep the file as it is (the answer of a closed question).</returns>
	public async Task<MessageBoxOutcome> AskReopenUnsavedAsync(string title, string encodingName, CancellationToken cancellationToken)
	{
		MessageBoxOutcome answer = await messages
			.ShowAsync(
				localization.Format("~TombIDE.Documents.ReopenUnsavedPrompt", title, encodingName),
				localization["~TombIDE.Documents.ReopenCaption"],
				MessageBoxButtons.YesNoCancel,
				MessageBoxIcon.Question,
				MessageBoxDefaultButton.Button3,
				cancellationToken)
			.ConfigureAwait(true);

		return answer is MessageBoxOutcome.Yes or MessageBoxOutcome.No ? answer : MessageBoxOutcome.Cancel;
	}

	/// <summary>
	/// Tells the user that something went wrong with a file, with the error icon.
	/// </summary>
	/// <param name="text">What went wrong.</param>
	/// <param name="caption">The title of the box.</param>
	/// <param name="cancellationToken">A token that closes the box.</param>
	/// <returns>A task that completes when the user closed the box.</returns>
	public Task ReportErrorAsync(string text, string caption, CancellationToken cancellationToken = default)
		=> messages.ShowErrorAsync(text, caption, cancellationToken);

	/// <summary>
	/// Tells the user that a file was renamed by another program and the tab could not follow it: the tab stays where it is, with its text.
	/// </summary>
	/// <param name="oldName">The name the file had.</param>
	/// <param name="newName">The name the file has now.</param>
	/// <returns>A task that completes when the user closed the box.</returns>
	public Task ReportRenameNotFollowedAsync(string oldName, string newName)
		=> messages.ShowErrorAsync(localization.Format("~TombIDE.Documents.RenameNotFollowedPrompt", oldName, newName), localization["~TombIDE.Documents.RenameNotFollowedCaption"]);

	/// <summary>
	/// Asks whether to restore the unsaved files of a session of the old studio that did not close properly (the question of WinForms, parity inventory 12).
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns><see langword="true"/> to restore the files; <see langword="false"/> to drop the backups (No, and the answer of a closed question).</returns>
	public async Task<bool> AskRestoreSessionAsync(CancellationToken cancellationToken)
		=> await messages
			.ConfirmAsync(localization["~TombIDE.Documents.RestoreSessionPrompt"], localization["~TombIDE.Documents.RestoreSessionCaption"], isRisky: false, cancellationToken)
			.ConfigureAwait(true);

	/// <summary>
	/// Asks whether to delete backup files of the old studio for good, because their volume has no recycle bin.
	/// </summary>
	/// <param name="backups">The full paths of the backup files.</param>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns><see langword="true"/> to delete them permanently; <see langword="false"/> to leave them (No, and the answer of a closed question).</returns>
	public Task<bool> AskDeleteBackupsPermanentlyAsync(IReadOnlyList<string> backups, CancellationToken cancellationToken)
	{
		const int maxListed = 8;

		string names = string.Join('\n', backups.Take(maxListed).Select(static path => "- " + path));

		if (backups.Count > maxListed)
			names += "\n- ... (" + (backups.Count - maxListed) + " more)";

		return messages.ConfirmAsync(
			localization.Format("~TombIDE.Documents.DeleteBackupsPrompt", backups.Count, names),
			localization["~TombIDE.Documents.DeleteBackupsCaption"],
			isRisky: true,
			cancellationToken);
	}

	/// <summary>
	/// Asks a yes or no question for an editor command (clear all bookmarks).
	/// </summary>
	/// <param name="text">The question.</param>
	/// <param name="caption">The title of the box.</param>
	/// <returns><see langword="true"/> when the user answered Yes.</returns>
	public Task<bool> ConfirmAsync(string text, string caption)
		=> messages.ConfirmAsync(text, caption);

	/// <summary>
	/// Creates the labels of the editors from the string table: the quick fix row of a diagnostic popup, the links of the hover card, and the box that asks whether to clear the bookmarks, which is titled with the
	/// title of its command.
	/// </summary>
	/// <returns>The labels.</returns>
	public ScriptEditorLabels CreateEditorLabels()
		=> new()
		{
			QuickFix = localization["~TombIDE.Documents.QuickFix"],
			GoToDefinition = localization["~TombIDE.Documents.GoToDefinition"],
			FindReferences = localization["~TombIDE.Documents.FindReferences"],
			ClearBookmarksPrompt = localization["~TombIDE.Documents.ClearBookmarksPrompt"],
			ClearBookmarksCaption = localization["~TombIDE.Commands.edit.clearBookmarks"]
		};

	/// <summary>
	/// Asks whether to apply an edit whose annotations ask for confirmation (a rename of a language service that wants the user to look).
	/// </summary>
	/// <param name="groups">The annotated changes, one group per label.</param>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns><see langword="true"/> to apply the whole edit.</returns>
	public Task<bool> ConfirmAnnotatedEditAsync(IReadOnlyList<ChangeAnnotationGroup> groups, CancellationToken cancellationToken)
	{
		string lines = string.Join('\n', groups.Select(static group => group.Descriptions.Count == 0
			? $"- {group.Label} ({group.DocumentUris.Count})"
			: $"- {group.Label} ({group.DocumentUris.Count}): {string.Join(' ', group.Descriptions)}"));

		return messages.ConfirmAsync(
			localization.Format("~TombIDE.Documents.ConfirmEditPrompt", lines),
			localization["~TombIDE.Documents.ConfirmEditCaption"],
			isRisky: false,
			cancellationToken);
	}
}

/// <summary>
/// The answers to the question of a save that met a file another program changed.
/// </summary>
internal enum SaveConflictChoice
{
	/// <summary>Keep the text and the file as they are (the zero value, so an answer that nothing set loses no text).</summary>
	Cancel = 0,

	/// <summary>Write the text over the file, as WinForms did.</summary>
	Overwrite,

	/// <summary>Reload the file and drop the unsaved text.</summary>
	Reload,

	/// <summary>Write the text to another file.</summary>
	SaveAs
}

/// <summary>
/// The answers to the question about typed text that overlaps a change of another writer.
/// </summary>
internal enum ViewConflictChoice
{
	/// <summary>Nothing changes now; the typed text stays unpublished until the user decides (the zero value, so an answer that nothing set loses no text).</summary>
	DecideLater = 0,

	/// <summary>Keep the typed text where the changes overlap.</summary>
	KeepMine,

	/// <summary>Take the text of the other writer where the changes overlap.</summary>
	UseOther
}

/// <summary>
/// The answers to the question about a file that changed on disk under unsaved text.
/// </summary>
internal enum ExternalChangeChoice
{
	/// <summary>Nothing changes now (the zero value, so an answer that nothing set loses no text).</summary>
	DecideLater = 0,

	/// <summary>Reload the file and drop the unsaved text.</summary>
	ReloadFromDisk,

	/// <summary>Keep the unsaved text and overwrite the file with it.</summary>
	KeepMine
}
