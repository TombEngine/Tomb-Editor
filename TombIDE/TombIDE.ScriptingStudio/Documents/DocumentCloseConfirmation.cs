using Nickelony.CodeKit.Documents.Views.Layout;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.MessageBox;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Asks what becomes of unsaved text: of the document whose last tab closes (one question), and of every document with unsaved text when
/// TombIDE closes or the script folder changes (one question per document, as WinForms asked).
/// </summary>
/// <remarks>
/// <para>
/// The closer calls <see cref="ConfirmAsync"/> once for each document with unsaved text, and a cancelled question keeps the tab. A save
/// that fails asks to try again (Retry or Cancel); cancelling keeps the text.
/// </para>
/// <para>
/// <see cref="ConfirmAllAsync"/> asks every question first and acts afterwards, so nothing is dropped unless every question was answered and
/// every save succeeded: Cancel at any question, or a save the user gave up on, leaves every document as it was (the saves that succeeded
/// stay saved).
/// </para>
/// </remarks>
internal sealed class DocumentCloseConfirmation(DocumentPrompts prompts)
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
		switch (await prompts.AskSaveChangesAsync(DocumentSession.TitleOf(tab), cancellationToken).ConfigureAwait(true))
		{
			case MessageBoxOutcome.Yes:
				return await SaveUntilDoneAsync(session, tab.DocumentUri, cancellationToken).ConfigureAwait(true) ? EditorTabCloseDecision.Close : EditorTabCloseDecision.Keep;

			// The unsaved text is dropped with the last tab of the document (DocumentSession releases it once the tab is closed).
			case MessageBoxOutcome.No:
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
	/// Saves a document as the user's save does; a failure asks whether to try again.
	/// </summary>
	/// <param name="session">The documents.</param>
	/// <param name="documentUri">The document.</param>
	/// <param name="cancellationToken">A token that cancels the save and the questions.</param>
	/// <returns><see langword="true"/> when the file was written; <see langword="false"/> when the user gave up.</returns>
	public async Task<bool> SaveUntilDoneAsync(DocumentSession session, DocumentUri documentUri, CancellationToken cancellationToken)
	{
		while (true)
		{
			DocumentSaveResult result = await session.SaveAsync(documentUri, DocumentSaveOrigin.User, cancellationToken).ConfigureAwait(true);

			if (result.Succeeded)
				return true;

			// A text the file cannot store: the user chooses between cancelling (the file stays as it is) and keeping the text in UTF-8 with a byte-order
			// mark, which the build rejects until the character is removed (T47a).
			if (result is { Outcome: DocumentSaveOutcome.Unencodable, Character: { } character, Encoding: { } encodingName })
			{
				if (!await prompts.AskSaveAsUtf8Async(session.NameOf(documentUri), character, encodingName, cancellationToken).ConfigureAwait(true))
					return false;

				DocumentSaveResult converted = await session.SaveWithFormatAsync(documentUri, DocumentFormats.Utf8WithBom, DocumentSaveOrigin.User, cancellationToken).ConfigureAwait(true);

				if (converted.Succeeded)
					return true;

				result = converted;
			}

			if (!await prompts.AskRetrySaveAsync(session.NameOf(documentUri), result.Reason, cancellationToken).ConfigureAwait(true))
				return false;
		}
	}
}
