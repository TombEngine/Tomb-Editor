using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.TextFiles;
using System.Threading;
using System.Threading.Tasks;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// "Reopen with encoding" and "Save with encoding" (plan T47a), which the encoding item of the status bar offers.
/// </summary>
/// <remarks>
/// <para>
/// Reopen reads the file again with the chosen encoding in every editor of the document. A document with unsaved changes cannot be read again (the
/// text would replace them), so the user decides first: save them, drop them, or cancel. A file that cannot be read with the encoding is reported and
/// stays as it was.
/// </para>
/// <para>
/// Save writes the file in the chosen encoding, with or without a byte-order mark, and the document keeps it from then on; a text with a character
/// the encoding cannot store is refused with a message that names the character, and nothing is written.
/// </para>
/// </remarks>
internal sealed class DocumentEncodingService(
	DocumentSession documents,
	DocumentCloseConfirmation confirmation,
	DocumentPrompts prompts,
	ILocalizationService localization,
	ILogger<DocumentEncodingService> logger)
{
	/// <summary>
	/// Reads the format of a document: its encoding, byte-order mark and line terminator style.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="format">The format when the session tracks the document.</param>
	/// <returns><see langword="true"/> when the document is tracked.</returns>
	public bool TryGetFormat(DocumentUri documentUri, out TextFileFormat format)
	{
		if (documents.Store.TryGetSnapshot(documentUri, out DocumentSnapshot? snapshot))
		{
			format = snapshot.FileFormat;

			return true;
		}

		format = default;

		return false;
	}

	/// <summary>
	/// Reads the file of a document again with an encoding.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="encoding">The encoding to read the file with; a byte-order mark in the file decides the encoding of a file that has one.</param>
	/// <param name="cancellationToken">A token that cancels the reopen.</param>
	/// <returns><see langword="true"/> when the document shows the file read with the encoding.</returns>
	public async Task<bool> ReopenAsync(DocumentUri documentUri, TextEncoding encoding, CancellationToken cancellationToken = default)
	{
		string name = documents.NameOf(documentUri);

		while (true)
		{
			DocumentViewCoordinatorPublicationResult published = await documents.Coordinator.PublishPendingEditsAsync(documentUri, cancellationToken).ConfigureAwait(true);

			if (published.Snapshot is not { } current)
				return false;

			var reloaded = await documents.Coordinator.ReloadAsync(new DocumentReloadRequest(current.Identity, encoding), cancellationToken).ConfigureAwait(true);

			switch (reloaded.StoreResult?.Outcome)
			{
				case DocumentReloadOutcome.Reloaded or DocumentReloadOutcome.Unchanged:
					return true;

				// The store never reads a document with unsaved changes again, because the text would replace them: the user decides what happens to them.
				case DocumentReloadOutcome.UnsavedChanges:
					switch (await prompts.AskReopenUnsavedAsync(name, encoding.DisplayName, cancellationToken).ConfigureAwait(true))
					{
						case MessageBoxOutcome.Yes:
							if (!await confirmation.SaveUntilDoneAsync(documents, documentUri, cancellationToken).ConfigureAwait(true))
								return false;

							break;

						case MessageBoxOutcome.No:
							if (!await documents.DiscardAsync(documentUri, cancellationToken).ConfigureAwait(true))
								return false;

							break;

						default:
							return false;
					}

					break;

				default:
					logger.LogWarning("The document {Document} could not be read again with {Encoding}: {Outcome}.", documentUri, encoding.DisplayName, reloaded.StoreResult?.Outcome);

					await prompts
						.ReportErrorAsync(localization.Format("~TombIDE.Documents.ReopenFailedPrompt", name, encoding.DisplayName), localization["~TombIDE.Documents.ReopenCaption"], cancellationToken)
						.ConfigureAwait(true);

					return false;
			}
		}
	}

	/// <summary>
	/// Saves a document in another encoding.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="format">The encoding and the byte-order mark to write with.</param>
	/// <param name="cancellationToken">A token that cancels the save.</param>
	/// <returns><see langword="true"/> when the file was written in the format.</returns>
	public async Task<bool> SaveWithEncodingAsync(DocumentUri documentUri, TextFileFormat format, CancellationToken cancellationToken = default)
	{
		DocumentSessionSaveResult result = await documents.SaveWithFormatAsync(documentUri, format, DocumentSaveOrigin.User, cancellationToken).ConfigureAwait(true);

		if (result.Succeeded)
			return true;

		logger.LogWarning("The document {Document} was not saved as {Encoding}: {Outcome} {Reason}", documentUri, format.EncodingDisplayName, result.Outcome, result.Reason);

		await prompts
			.ReportErrorAsync(
				localization.Format("~TombIDE.Documents.SaveWithEncodingFailedPrompt", documents.NameOf(documentUri), format.EncodingDisplayName, result.Reason ?? string.Empty),
				localization["~TombIDE.Documents.SaveFailedCaption"],
				cancellationToken)
			.ConfigureAwait(true);

		return false;
	}
}
