using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// A key press raised on an element of the studio, so the key router and the handlers of the controls see it as they see a key of the user.
/// </summary>
/// <remarks>
/// A test holds no real key, so the Control key is put into the keyboard state of the thread, which never reaches another application, and put back after the press.
/// </remarks>
internal static class RoutedKey
{
	private const int ControlKey = 0x11;
	private const int LeftControlKey = 0xA2;
	private const byte KeyDownBit = 0x80;

	/// <summary>
	/// Raises the preview of a key down on an element.
	/// </summary>
	/// <param name="target">The element that has the focus in the test.</param>
	/// <param name="key">The key.</param>
	/// <param name="control">Whether Control is held.</param>
	/// <returns><see langword="true"/> when something handled the key.</returns>
	public static bool Preview(FrameworkElement target, Key key, bool control)
	{
		byte[] saved = new byte[256];

		_ = GetKeyboardState(saved);

		byte[] held = (byte[])saved.Clone();

		if (control)
		{
			held[ControlKey] |= KeyDownBit;
			held[LeftControlKey] |= KeyDownBit;
		}

		_ = SetKeyboardState(held);

		try
		{
			PresentationSource? source = PresentationSource.FromVisual(target);
			using var fallback = source is null ? new HwndSource(new HwndSourceParameters("key-press")) : null;
			PresentationSource presentation = source ?? fallback ?? throw new InvalidOperationException("No presentation source.");
			var args = new KeyEventArgs(Keyboard.PrimaryDevice, presentation, Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };

			target.RaiseEvent(args);

			return args.Handled;
		}
		finally
		{
			_ = SetKeyboardState(saved);
		}
	}

	[DllImport("user32.dll")]
	private static extern bool GetKeyboardState(byte[] keyStates);

	[DllImport("user32.dll")]
	private static extern bool SetKeyboardState(byte[] keyStates);
}
