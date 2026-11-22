using Nickelony.CodeKit.LanguageFeatures.Controllers.Hover;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;

namespace TombLib.Scripting.UI.ClassicScript;

public sealed partial class ClassicScriptEditor
{
	private HoverDecision BuildHoverDecision(int hoveredOffset)
	{
		TryGetDiagnosticInfo(hoveredOffset, out Diagnostic? diagnosticInfo, allowLineFallback: false);

		return new HoverDecision
		{
			ShouldRequestHover = true,
			RequestOffset = hoveredOffset,
			CanShowHoverContent = true,
			CanShowDiagnosticFallback = false,
			Diagnostic = diagnosticInfo,
		};
	}
}
