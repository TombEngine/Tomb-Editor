using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Settings;
using TombLib.Scripting.IrisScript;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;

/// <summary>
/// Makes the string table editor of a language file (plan phase 6, string table editor): a second view of the document of the file, attached to the
/// coordinator that the text editors use.
/// </summary>
internal sealed class StringTableEditorFactory(IUiDispatcher dispatcher, ILocalizationService localization, EditorSettingsService editor, ProblemsService problems, ILogger<StringTableEditorFactory> logger) : IStudioEditorFactory
{
	private int _count;

	/// <inheritdoc/>
	public string EditorId => IrisScriptLanguage.StringTableEditorId;

	/// <inheritdoc/>
	public async Task<IStudioEditor?> CreateAsync(EditorCreationContext context, CancellationToken cancellationToken)
	{
		DocumentSession session = context.Session;
		var document = new StringTableDocumentView($"strings-{++_count}", dispatcher);

		DocumentViewCoordinatorOpenResult attached = await session.Coordinator.AttachViewAsync(context.Snapshot.DocumentUri, document, cancellationToken).ConfigureAwait(true);

		if (attached.Outcome is not (DocumentViewCoordinatorOpenOutcome.Opened or DocumentViewCoordinatorOpenOutcome.AlreadyOpen))
		{
			document.Dispose();
			logger.LogWarning("The string table of {Document} could not be attached to its document: {Outcome}.", context.Snapshot.DocumentUri, attached.Outcome);

			return null;
		}

		var history = new StringTableHistory(session.Undo, document, context.Snapshot.DocumentUri);
		var diagnostics = new ProblemsStringTableDiagnostics(problems, context.Snapshot.DocumentUri, session.IdentityPolicy.Comparer);
		var viewModel = new StringTableViewModel(document, history, localization, () => ViewCodeAsync(session, document), diagnostics, editor, action => dispatcher.Post(action));

		return new StringTableEditor(session.Coordinator, document, history, viewModel);
	}

	// The same file in the text editor, which opens in a group beside the table when the table's group shows the file already.
	private static async Task ViewCodeAsync(DocumentSession session, StringTableDocumentView document)
	{
		if (document.DocumentUri?.LocalPath is { } path)
			_ = await session.OpenAsync(path, editorId: TextStudioEditor.Id).ConfigureAwait(true);
	}
}
