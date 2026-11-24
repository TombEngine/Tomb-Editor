using System.Windows.Forms;
using System.Windows.Forms.Integration;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// The <see cref="ElementHost"/> of the studio, which keeps its size while the form is minimized.
/// </summary>
/// <remarks>
/// <para>
/// A minimized form has no client area, so a docked host is laid out at 0 by 0 and, on the restore, back. The WPF tree under it measures and arranges at both sizes,
/// and the docking panel squeezes the panes into nothing (a pane never gets less than its minimum) and does not give them their sizes back: the bottom dock came back
/// at its minimum height. The host ignores an empty size and any size that the minimized form gives it, so the WPF content sees neither change and every dock keeps
/// its size. The layout of the form calls this with <see cref="BoundsSpecified.None"/>, so the size itself is what is tested.
/// </para>
/// </remarks>
internal sealed class StableElementHost : ElementHost
{
	/// <inheritdoc/>
	protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
	{
		if (IsHandleCreated && (width <= 0 || height <= 0 || FindForm() is { WindowState: FormWindowState.Minimized }))
			return;

		base.SetBoundsCore(x, y, width, height, specified);
	}
}
