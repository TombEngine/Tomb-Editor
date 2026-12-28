using System.Windows.Input;
using TombLib.Workbench.Wpf.Input;

namespace TombIDE.Studio;

/// <summary>
/// Keeps every key from the shell while the focus is in a Scripting Studio, so that the studio has it first. The commands of the shell look after that themselves
/// (<see cref="StudioFocus.IsKeyAvailable"/>), but those of extensions do not know the studio. A key that the studio lets through still comes to the shell (<see cref="StudioKeyFallThrough"/>).
/// </summary>
/// <param name="focus">The probe of the focus in a studio.</param>
public sealed class StudioKeyGate(StudioFocus focus) : IWorkbenchKeyGate
{
	/// <inheritdoc/>
	public KeyGateDecision Check(KeyEventArgs e)
		=> focus.IsInStudio ? KeyGateDecision.Ignore : KeyGateDecision.Dispatch;
}
