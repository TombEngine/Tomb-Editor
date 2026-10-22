using Nickelony.IDEKit.AvalonEdit.LanguageFeatures.Hover;
using Nickelony.IDEKit.LanguageFeatures.Controllers.Hover;
using Nickelony.IDEKit.LanguageFeatures.Diagnostics;
using Nickelony.IDEKit.LanguageFeatures.Hover;
	using System.Threading;
	using System.Threading.Tasks;

namespace TombLib.Scripting.ClassicScript;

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
