
using Nickelony.CodeKit.LanguageFeatures.Hover;
	using System.Threading;
	using System.Threading.Tasks;

namespace TombLib.Scripting.TRX;

public sealed partial class TRXEditor
{
	/// <inheritdoc/>
	protected override bool CanShowDiagnosticFallback => true;
}
