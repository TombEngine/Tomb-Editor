using Nickelony.CodeKit.Documents;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.MessageBox;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Asks what becomes of unsaved text: of the document whose last tab closes (one question), and of every document with unsaved text when
/// TombIDE closes or the script folder changes (one question per document, as WinForms asked).
/// </summary>
/// <remarks>
/// <para>
/// The closer calls <see cref="ConfirmAsync"/> once for each document with unsaved text, and a cancelled question keeps the tab. A save
/// that fails asks to try again (Retry or Cancel); cancelling keeps the text. A save that finds the file changed by another program (the
/// user chose "Decide later", or the watcher missed the change) asks what should win instead of offering a retry that would meet the same
/// change again: overwrite the file (as WinForms wrote it), reload it, save the text as another file, or cancel.
/// </para>
/// <para>
/// <see cref="ConfirmAllAsync"/> asks every question first and acts afterwards, so nothing is dropped unless every question was answered and
/// every save succeeded: Cancel at any question, or a save the user gave up on, leaves every document as it was (the saves that succeeded
/// stay saved).
/// </para>
/// </remarks>
internal sealed class DocumentCloseConfirmation(DocumentPrompts prompts, IFileDialogs dialogs, ILocalizationService localization)
{
	/// <summary>
	/// Asks the question for a tab and acts on the answer.
	/// </summary>
	/// <param name="session">The documents the tab belongs to.</param>
	/// <param name="tab">The tab that closes.</param>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns><see cref="EditorTabCloseDecision.Close"/> when the tab may go, <see cref="EditorTabCloseDecision.Keep"/> otherwise.</returns>
	public async Task<EditorTabCloseDecision> ConfirmAsync(DocumentSession session, EditorTab tab, CancellationToken cancellationToken)
	{
		switch (await prompts.AskSaveChangesAsync(DocumentSession.GetTitle(tab), cancellationToken).ConfigureAwait(true))
		{
			case MessageBoxOutcome.Yes:
				return await SaveUntilDoneAsync(session, tab.DocumentUri, cancellationToken).ConfigureAwait(true) ? EditorTabCloseDecision.Close : EditorTabCloseDecision.Keep;

			// The unsaved text is dropped with the last tab of the document (DocumentSession closes its document once the tab is closed), and so is the text of a cell that is being edited.
			case MessageBoxOutcome.No:
				session.CancelInput(tab.DocumentUri);

				return EditorTabCloseDecision.Close;

			default:
				return EditorTabCloseDecision.Keep;
		}
	}

	/// <summary>
	/// Asks about every document with unsaved text, then saves the ones the user wants saved and drops the text of the others.
	/// </summary>
	/// <param name="session">The documents.</param>
	/// <param name="cancellationToken">A token that cancels the questions.</param>
	/// <returns><see langword="true"/> when no document has unsaved text any more (the caller may close); <see langword="false"/> when the user cancelled or gave up on a save.</returns>
	public async Task<bool> ConfirmAllAsync(DocumentSession session, CancellationToken cancellationToken)
	{
		var toSave = new List<DocumentUri>();
		var toDrop = new List<DocumentUri>();

		foreach (DocumentUri documentUri in session.GetModifiedDocuments())
		{
			// The tab of the document is shown first, so the user sees what the question is about.
			session.ShowDocument(documentUri);

			switch (await prompts.AskSaveChangesAsync(session.NameOf(documentUri), cancellationToken).ConfigureAwait(true))
			{
				case MessageBoxOutcome.Yes:
					toSave.Add(documentUri);
					break;

				case MessageBoxOutcome.No:
					toDrop.Add(documentUri);
					break;

				default:
					return false;
			}
		}

		foreach (DocumentUri documentUri in toSave)
		{
			if (!await SaveUntilDoneAsync(session, documentUri, cancellationToken).ConfigureAwait(true))
				return false;
		}

		foreach (DocumentUri documentUri in toDrop)
			await session.DiscardAsync(documentUri, cancellationToken).ConfigureAwait(true);

		return true;
	}

	/// <summary>
	/// Saves a document as the user's save does; a failure asks whether to try again, and a file that another program changed asks what should win.
	/// </summary>
	/// <param name="session">The documents.</param>
	/// <param name="documentUri">The document.</param>
	/// <param name="cancellationToken">A token that cancels the save and the questions.</param>
	/// <returns><see langword="true"/> when the document holds nothing unsaved any more (the file was written, the text went to another file, or the user chose the file on disk); <see langword="false"/> when the user gave up.</returns>
	public async Task<bool> SaveUntilDoneAsync(DocumentSession session, DocumentUri documentUri, CancellationToken cancellationToken)
	{
		while (true)
		{
			DocumentSessionSaveResult result = await session.SaveAsync(documentUri, DocumentSaveOrigin.User, cancellationToken).ConfigureAwait(true);

			if (result.Succeeded)
				return true;

			// A text the file cannot store: the user chooses between cancelling (the file stays as it is) and keeping the text in UTF-8 with a byte-order
			// mark, which the build rejects until the character is removed (T47a).
			if (result is { Outcome: DocumentSessionSaveOutcome.Unencodable, Character: { } character, Encoding: { } encodingName })
			{
				if (!await prompts.AskSaveAsUtf8Async(session.NameOf(documentUri), character, encodingName, cancellationToken).ConfigureAwait(true))
					return false;

				DocumentSessionSaveResult converted = await session.SaveWithFormatAsync(documentUri, DocumentFormats.Utf8WithBom, DocumentSaveOrigin.User, cancellationToken).ConfigureAwait(true);

				if (converted.Succeeded)
					return true;

				result = converted;
			}

			// The file changed under the text: a retry would meet the same change, so the user chooses what wins.
			if (result is { Outcome: DocumentSessionSaveOutcome.Conflict, ObservedStamp: { } observed })
			{
				switch (await prompts.AskSaveConflictAsync(session.NameOf(documentUri), cancellationToken).ConfigureAwait(true))
				{
					case SaveConflictChoice.Overwrite:
						result = await session.ResolveConflictAsync(documentUri, observed, DocumentConflictResolutionMode.ResolveWithLogical, DocumentSaveOrigin.User, cancellationToken).ConfigureAwait(true);
						break;

					case SaveConflictChoice.Reload:
						result = await session.ResolveConflictAsync(documentUri, observed, DocumentConflictResolutionMode.ResolveWithDisk, DocumentSaveOrigin.User, cancellationToken).ConfigureAwait(true);
						break;

					case SaveConflictChoice.SaveAs:
						if (await SaveAsAnotherFileAsync(session, documentUri, cancellationToken).ConfigureAwait(true))
							return true;

						// The dialog was cancelled or the save failed (and said so): the question comes again, so the user is never left without a way out.
						continue;

					default:
						return false;
				}

				if (result.Succeeded)
					return true;

				// The file changed once more, or the write failed: the conflict question comes again for a conflict, the retry question otherwise.
				if (result.Outcome == DocumentSessionSaveOutcome.Conflict)
					continue;
			}

			if (!await prompts.AskRetrySaveAsync(session.NameOf(documentUri), result.Reason, cancellationToken).ConfigureAwait(true))
				return false;
		}
	}

	/// <summary>
	/// Asks for a new file and saves the document there: the document, with every editor and tab of it, takes the new file. A file that exists is refused.
	/// </summary>
	/// <param name="session">The documents.</param>
	/// <param name="documentUri">The document.</param>
	/// <param name="cancellationToken">A token that cancels the save and the questions.</param>
	/// <returns><see langword="true"/> when the file was written; <see langword="false"/> when the user cancelled the dialog or the save failed (it was reported).</returns>
	public async Task<bool> SaveAsAnotherFileAsync(DocumentSession session, DocumentUri documentUri, CancellationToken cancellationToken)
	{
		if (documentUri.LocalPath is not { } path)
			return false;

		string? destination = dialogs.ChooseSavePath(Path.GetDirectoryName(path) ?? string.Empty, Path.GetFileName(path), localization["~TombIDE.Files.SaveAsTitle"]);

		if (destination is null)
			return false;

		DocumentSessionSaveResult result = await session.SaveAsAsync(documentUri, destination, DocumentSaveOrigin.User, cancellationToken).ConfigureAwait(true);

		if (result.Succeeded)
			return true;

		await prompts
			.ReportErrorAsync(localization.Format("~TombIDE.Files.SaveAsFailedPrompt", Path.GetFileName(path), Path.GetFileName(destination), result.Reason ?? string.Empty), localization["~TombIDE.Documents.SaveFailedCaption"], cancellationToken)
			.ConfigureAwait(true);

		return false;
	}
}
