using Nickelony.CodeKit.Documents.Views.Layout;
using Nickelony.Toolkit.MessageBox;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Asks what becomes of the unsaved text of a document whose last tab closes: save it, drop it, or keep the tab.
/// </summary>
/// <remarks>
/// The closer calls it once for each document with unsaved text, and a cancelled question keeps the tab. It is the question of a single tab;
/// the multi-document prompts of exit and "close all" are the later items of the documents slice.
/// </remarks>
internal sealed class DocumentCloseConfirmation(IMessageBoxService messages, ILocalizationService localization)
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
		MessageBoxOutcome answer = await messages
			.ShowAsync(
				localization.Format("~TombIDE.Documents.SaveChangesPrompt", DocumentSession.TitleOf(tab)),
				localization["~TombIDE.Documents.SaveChangesCaption"],
				MessageBoxButtons.YesNoCancel,
				MessageBoxIcon.Warning,
				MessageBoxDefaultButton.Button1,
				cancellationToken)
			.ConfigureAwait(true);

		switch (answer)
		{
			case MessageBoxOutcome.Yes:
				return await session.SaveAsync(tab.DocumentUri, cancellationToken).ConfigureAwait(true) ? EditorTabCloseDecision.Close : EditorTabCloseDecision.Keep;

			// The unsaved text is dropped with the last tab of the document (DocumentSession releases it once the tab is closed).
			case MessageBoxOutcome.No:
				return EditorTabCloseDecision.Close;

			default:
				return EditorTabCloseDecision.Keep;
		}
	}
}
