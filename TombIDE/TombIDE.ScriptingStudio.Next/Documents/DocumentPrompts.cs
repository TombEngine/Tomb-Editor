using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.Toolkit.MessageBox;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
	/// Asks a yes or no question for an editor command (clear all bookmarks).
	/// </summary>
	/// <param name="text">The question.</param>
	/// <returns><see langword="true"/> when the user answered Yes.</returns>
	public Task<bool> ConfirmAsync(string text)
		=> messages.ConfirmAsync(text);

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
