using Nickelony.IDEKit.Core.Diagnostics;
using Nickelony.IDEKit.LanguageFeatures.Controllers.Hover;
using Nickelony.IDEKit.LanguageFeatures.Diagnostics;
using Nickelony.IDEKit.LanguageFeatures.Hover;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using TombLib.Scripting.UI.Bases;
using TombLib.Scripting.UI.Rendering;
using TombLib.Scripting.UI.Resources;
using HoverPointerOptions = Nickelony.IDEKit.AvalonEdit.LanguageFeatures.Hover.HoverPointerOptions;
using PackageHoverControllerFactory = Nickelony.IDEKit.AvalonEdit.LanguageFeatures.Hover.HoverControllerFactory;

namespace TombLib.Scripting.UI.Hover;

/// <summary>
/// Creates <see cref="HoverController"/> instances with standard tooltip presentation wiring,
/// eliminating boilerplate across language-specific editor projects.
/// </summary>
public static class HoverControllerFactory
{
	// The editors request a hover from their own MouseHover event, so the controller asks for none when the pointer rests.
	private static readonly HoverPointerOptions s_hostDrivenRequests = new() { RestDelay = null };

	/// <summary>
	/// Creates a <see cref="HoverController"/> wired with the standard hover and combined tooltip presentation.
	/// </summary>
	/// <param name="editor">The text editor that owns the controller.</param>
	/// <param name="buildDecision">Produces the hover decision for a given offset.</param>
	/// <param name="requestHoverAsync">Resolves hover information asynchronously for a given offset.</param>
	public static HoverController Create(
		TextEditorBase editor,
		Func<int, HoverDecision> buildDecision,
		Func<int, CancellationToken, Task<HoverInformation?>> requestHoverAsync)
	{
		ArgumentNullException.ThrowIfNull(requestHoverAsync);
		return Create(editor, buildDecision, new DelegateHoverProvider(requestHoverAsync));
	}

	/// <summary>
	/// Creates a <see cref="HoverController"/> over a hover provider, wired with the standard hover and combined tooltip presentation.
	/// </summary>
	/// <param name="editor">The text editor that owns the controller.</param>
	/// <param name="buildDecision">Produces the hover decision for a given offset.</param>
	/// <param name="provider">The provider that answers a hover request.</param>
	/// <param name="resolveRequestOffset">Maps a hovered offset to the offset a request is made for; the hovered offset when omitted.</param>
	/// <param name="contextVersionProvider">Reports the host context version, so a result for an older context is discarded.</param>
	/// <param name="showTooltip">Shows the hover result; the standard presentation when omitted.</param>
	public static HoverController Create(
		TextEditorBase editor,
		Func<int, HoverDecision> buildDecision,
		IHoverProvider provider,
		Func<int, int?>? resolveRequestOffset = null,
		Func<int>? contextVersionProvider = null,
		Action<HoverInformation?, Diagnostic?>? showTooltip = null)
	{
		ArgumentNullException.ThrowIfNull(editor);
		ArgumentNullException.ThrowIfNull(buildDecision);
		ArgumentNullException.ThrowIfNull(provider);

		return PackageHoverControllerFactory.Create(
			editor.TextArea,
			provider,
			new HoverControllerHooks
			{
				BuildDecision = buildDecision,
				BuildRequest = offset => new HoverRequest(editor.LanguageDocumentId, editor.Text, offset),
				ResolveRequestOffset = resolveRequestOffset ?? (hoveredOffset => hoveredOffset),
				ContextVersionProvider = contextVersionProvider,
				ShowTooltip = showTooltip ?? ((hoverInfo, diagnosticInfo) => ShowStandardToolTip(editor, hoverInfo, diagnosticInfo))
			},
			s_hostDrivenRequests);
	}

	/// <summary>
	/// Shows the standard presentation of a hover result: the combined, hover or diagnostic tooltip, or none.
	/// </summary>
	public static void ShowStandardToolTip(TextEditorBase editor, HoverInformation? hoverInfo, Diagnostic? diagnosticInfo)
	{
		ArgumentNullException.ThrowIfNull(editor);

		if (hoverInfo is not null && diagnosticInfo is not null)
			ShowStandardCombinedToolTip(editor, hoverInfo, diagnosticInfo);
		else if (hoverInfo is not null)
			ShowStandardHoverToolTip(editor, hoverInfo);
		else if (diagnosticInfo is not null)
			editor.ShowDiagnosticToolTip(diagnosticInfo);
		else
			editor.HideToolTip();
	}

	/// <summary>
	/// Shows a standard hover tooltip populated from <see cref="TextHoverToolTipContentFactory.CreateHoverContent"/>.
	/// </summary>
	public static void ShowStandardHoverToolTip(TextEditorBase editor, HoverInformation hoverInfo)
	{
		ArgumentNullException.ThrowIfNull(editor);
		ArgumentNullException.ThrowIfNull(hoverInfo);

		editor.ShowToolTip(
			content: TextHoverToolTipContentFactory.CreateHoverContent(
				hoverInfo: hoverInfo,
				foreground: TextEditorColorPalette.ToolTipForeground,
				background: TextEditorColorPalette.ToolTipBackground),

			border: TextEditorColorPalette.ToolTipBorder,
			background: TextEditorColorPalette.ToolTipBackground);
	}

	/// <summary>
	/// Shows a combined hover + diagnostic tooltip populated from <see cref="TextHoverToolTipContentFactory.CreateCombinedContent"/>.
	/// </summary>
	public static void ShowStandardCombinedToolTip(
		TextEditorBase editor,
		HoverInformation hoverInfo,
		Diagnostic diagnosticInfo)
	{
		ArgumentNullException.ThrowIfNull(editor);
		ArgumentNullException.ThrowIfNull(hoverInfo);
		ArgumentNullException.ThrowIfNull(diagnosticInfo);

		editor.ShowToolTip(
			content: TextHoverToolTipContentFactory.CreateCombinedContent(
				hoverInfo: hoverInfo,
				diagnosticInfo: diagnosticInfo,
				foreground: TextEditorColorPalette.ToolTipForeground,
				background: TextEditorColorPalette.ToolTipBackground,
				maxWidth: ToolTipDefaults.TextMaxWidth,
				fontSize: ToolTipDefaults.TextFontSize,
				getDiagnosticColors: GetDiagnosticColors),

			border: TextEditorColorPalette.ToolTipBorder,
			background: TextEditorColorPalette.ToolTipBackground);
	}

	/// <summary>
	/// Resolves diagnostic tooltip border and background colors for the given severity.
	/// </summary>
	public static (SolidColorBrush Border, SolidColorBrush Background) GetDiagnosticColors(DiagnosticSeverity severity)
	{
		TextEditorToolTipHelper.GetDiagnosticToolTipColors(severity, out SolidColorBrush border, out SolidColorBrush background);
		return (border, background);
	}

	/// <summary>
	/// Answers a hover request through a callback that takes the hovered offset.
	/// </summary>
	private sealed class DelegateHoverProvider(Func<int, CancellationToken, Task<HoverInformation?>> requestHoverAsync) : IHoverProvider
	{
		public Task<HoverInformation?> GetHoverAsync(HoverRequest request, CancellationToken cancellationToken = default)
			=> requestHoverAsync(request.HoveredOffset, cancellationToken);
	}
}
