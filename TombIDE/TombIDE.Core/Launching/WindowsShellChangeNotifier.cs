using System;
using System.Runtime.InteropServices;

namespace TombIDE.Core.Launching;

/// <summary>
/// Calls <c>SHChangeNotify</c> of the Windows shell.
/// </summary>
public sealed class WindowsShellChangeNotifier : IShellChangeNotifier
{
	private const int ItemUpdated = 0x00002000; // SHCNE_UPDATEITEM
	private const uint PathWide = 0x0005; // SHCNF_PATHW

	/// <inheritdoc/>
	public void NotifyItemUpdated(string path)
		=> SHChangeNotify(ItemUpdated, PathWide, path, IntPtr.Zero);

	[DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
	private static extern void SHChangeNotify(int eventId, uint flags, string item1, IntPtr item2);
}
