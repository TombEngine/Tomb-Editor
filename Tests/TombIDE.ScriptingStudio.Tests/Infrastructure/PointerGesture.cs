using ICSharpCode.AvalonEdit.Editing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// A Ctrl+click on the text of an editor, raised on the press handler that the editor itself attached for its definitions, so the whole path of
/// the click (the claim of the press, the request, the navigation) runs as it does for the user.
/// </summary>
/// <remarks>
/// A test holds no real pointer over rendered text and no real key, so the two readings of the session are replaced: the offset under the press
/// (the session reads the layout of the text) and the Control key (the thread keyboard state, which never reaches another application).
/// </remarks>
internal static class PointerGesture
{
	private const int ControlKey = 0x11;
	private const int LeftControlKey = 0xA2;
	private const byte KeyDownBit = 0x80;

	/// <summary>
	/// Presses the left button with Control held over an offset of the editor, and waits until the navigation of the press is over.
	/// </summary>
	/// <param name="view">The editor view.</param>
	/// <param name="offset">The offset of the text under the press.</param>
	/// <returns><see langword="true"/> when the editor claimed the press for a navigation.</returns>
	public static async Task<bool> CtrlClickAsync(ScriptEditorView view, int offset)
	{
		object session = Get(view, "Session");
		object navigation = Get(session, "Navigation");
		object pointer = GetField(navigation, "_pointerNavigation")
			?? throw new InvalidOperationException("The language of the view has no definitions, so a click navigates nowhere.");

		SetField(pointer, "_getOffsetOverText", new Func<Point, int?>(_ => offset));

		byte[] state = new byte[256];

		_ = GetKeyboardState(state);

		byte[] held = (byte[])state.Clone();

		held[ControlKey] |= KeyDownBit;
		held[LeftControlKey] |= KeyDownBit;

		_ = SetKeyboardState(held);

		try
		{
			TextArea area = view.Editor.TextArea;

			var press = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
			{
				RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent,
				Source = area
			};

			area.RaiseEvent(press);

			if (!press.Handled)
				return false;

			await ((Task)Get(pointer, "CurrentNavigation")).ConfigureAwait(true);

			return true;
		}
		finally
		{
			_ = SetKeyboardState(state);
		}
	}

	private static object Get(object target, string property)
		=> target.GetType().GetProperty(property, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(target)
			?? throw new InvalidOperationException($"{target.GetType().Name}.{property} is not there.");

	private static object? GetField(object target, string field)
		=> target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target);

	private static void SetField(object target, string field, object value)
		=> (target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new InvalidOperationException($"{target.GetType().Name}.{field} is not there."))
			.SetValue(target, value);

	[DllImport("user32.dll")]
	private static extern bool GetKeyboardState(byte[] keyStates);

	[DllImport("user32.dll")]
	private static extern bool SetKeyboardState(byte[] keyStates);
}
