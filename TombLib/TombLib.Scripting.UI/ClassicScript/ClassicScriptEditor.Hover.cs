using Nickelony.CodeKit.LanguageFeatures.Controllers.Hover;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Wpf.Hover;
	using System.Threading;
	using System.Threading.Tasks;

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
