using Nickelony.CodeKit.Editor.Navigation;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.AsyncCoordination.Requests;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Scripting.UI.Lua;

public sealed partial class LuaEditor
{
	/// <summary>
	/// Owns Lua definition-navigation request state and the editor-side flow for F12 and Ctrl+Click navigation.
	/// </summary>
	private sealed class LuaDefinitionNavigationController
	{
		private readonly LuaEditor _editor;
		private readonly LatestRequestGate _latestRequestCoordinator = new();

		internal LuaDefinitionNavigationController(LuaEditor editor)
		{
			_editor = editor;
		}

		internal void CancelPendingRequest()
			=> _latestRequestCoordinator.CancelPendingRequest();

		internal void InvalidateRequests()
			=> _latestRequestCoordinator.Invalidate();

		internal async Task<bool> TryNavigateAsync(int offset, CancellationToken cancellationToken)
		{
			if (!_editor.IsIntelliSenseAvailable())
				return false;

			var intelliSenseProvider = _editor.IntelliSenseProvider;

			if (intelliSenseProvider is null)
				return false;

			if (!LuaEditorInteractionRules.TryGetDefinitionStartOffset(_editor.Document, offset, out int definitionOffset))
				return false;

			int requestDocumentVersion = _editor.DocumentVersion;
			int requestGeneration = _editor.SessionGeneration;

			DocumentUri documentUri = _editor.LanguageDocumentUri;
			string text = _editor.Text;
			string symbolName = _editor.GetCodeEditor().GetWordFromOffset(definitionOffset) ?? string.Empty;

			try
			{
				RequestOutcome outcome = await _latestRequestCoordinator.RunAsync(
					(intelliSenseProvider, documentUri, text, symbolName, requestDocumentVersion, requestGeneration, definitionOffset),
					(state, token) => state.intelliSenseProvider.GetDefinitionAsync(
						new DefinitionRequest(state.documentUri, state.text, state.symbolName, symbolOffset: state.definitionOffset), token),
					(state, location) => location is not null
						&& _editor.DocumentVersion == state.requestDocumentVersion
						&& _editor.SessionGeneration == state.requestGeneration
						&& _editor.IsLoaded
						&& _editor.IsIntelliSenseAvailable(),
					location =>
					{
						if (location is not null)
							_editor.DefinitionNavigationRequested?.Invoke(location);
					},
					continueOnCapturedContext: true,
					onFailure: null,
					cancellationToken).ConfigureAwait(true);

				return outcome is RequestOutcome.Completed;
			}
			catch (Exception exception)
			{
				LogEditorFailure("Go to definition", exception);
				return false;
			}
		}
	}
}
