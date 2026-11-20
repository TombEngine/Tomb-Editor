using Nickelony.CodeKit.Editor.Navigation;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Hover;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using TombLib.Scripting.UI.Hover;

namespace TombLib.Scripting.Lua;

public sealed partial class LuaEditor
{
	/// <inheritdoc/>
	protected override async Task HandleMouseHover(MouseEventArgs e)
		=> await _hoverController.RequestAsync().ConfigureAwait(true);

	/// <summary>
	/// Owns Lua hover request state, request eligibility checks, and hover-versus-diagnostic tooltip presentation.
	/// </summary>
	private sealed class LuaHoverController : IHoverProvider
	{
		private readonly LuaEditor _editor;
		private readonly HoverController _controller;

		internal LuaHoverController(LuaEditor editor)
		{
			_editor = editor;
			_controller = HoverControllerFactory.Create(
				editor,
				BuildDecision,
				provider: this,
				resolveRequestOffset: TryResolveRequestOffset,
				contextVersionProvider: () => _editor.SessionGeneration);
		}

		internal Task RequestAsync() => _controller.RequestAsync();

		internal void CancelInFlightRequest() => _controller.CancelInFlightRequest();

		internal void InvalidateRequests() => _controller.InvalidateRequests();

		internal void Dispose() => _controller.Dispose();

		private HoverDecision BuildDecision(int hoveredOffset)
		{
			_editor.TryGetDiagnosticInfo(hoveredOffset, out Diagnostic? diagnosticInfo, allowLineFallback: false);
			bool canShowToolTip = LuaEditorInteractionRules.CanShowHover(_editor.IsCompletionWindowOpen, _editor._signatureHelpController.IsVisible);
			int hoverOffset = 0;
			bool shouldRequestHover = false;

			if (_editor.IsIntelliSenseAvailable()
				&& canShowToolTip
				&& LuaEditorInteractionRules.TryGetHoverOffset(_editor.Document, hoveredOffset, out hoverOffset))
			{
				shouldRequestHover = !string.IsNullOrWhiteSpace(_editor.GetCodeEditor().GetWordFromOffset(hoverOffset));
			}

			return new HoverDecision
			{
				ShouldRequestHover = shouldRequestHover,
				RequestOffset = shouldRequestHover ? hoverOffset : 0,
				CanShowHoverContent = canShowToolTip,
				CanShowDiagnosticFallback = canShowToolTip,
				Diagnostic = diagnosticInfo,
			};
		}

		private int? TryResolveRequestOffset(int hoveredOffset)
		{
			if (!LuaEditorInteractionRules.CanShowHover(_editor.IsCompletionWindowOpen, _editor._signatureHelpController.IsVisible))
				return null;

			if (!LuaEditorInteractionRules.TryGetHoverOffset(_editor.Document, hoveredOffset, out int hoverOffset))
				return null;

			return string.IsNullOrWhiteSpace(_editor.GetCodeEditor().GetWordFromOffset(hoverOffset))
				? null
				: hoverOffset;
		}

		public async Task<HoverInformation?> GetHoverAsync(HoverRequest request, CancellationToken cancellationToken = default)
		{
			if (!_editor.IsIntelliSenseAvailable())
				return null;

			var intelliSenseProvider = _editor.IntelliSenseProvider;

			if (intelliSenseProvider is null)
				return null;

			return await intelliSenseProvider.GetHoverAsync(request, cancellationToken).ConfigureAwait(true);
		}
	}
}
