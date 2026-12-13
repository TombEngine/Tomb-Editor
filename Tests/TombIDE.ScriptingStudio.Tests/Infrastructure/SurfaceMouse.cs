using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Rendering;
using System.Reflection;
using System.Windows;
using System.Windows.Input;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// A click on the text of an editor surface, raised the way the input system raises it: the press and the release are the preview and the bubbling events of the element under
/// the pointer, and while an element holds the capture of the mouse (the text area takes it on a press, to select) the release goes to that element and not to the one under
/// the pointer.
/// </summary>
/// <remarks>
/// A test holds no real pointer, so the place of an event is not read from the device: the view under test is told where the pointer is.
/// </remarks>
internal static class SurfaceMouse
{
	/// <summary>
	/// Gets the place of the middle of a character of the text, in the coordinates of the editor.
	/// </summary>
	/// <param name="editor">The editor.</param>
	/// <param name="line">The one-based row.</param>
	/// <param name="column">The one-based column of the character.</param>
	/// <returns>The place.</returns>
	public static Point OverText(TextEditor editor, int line, int column)
	{
		TextView textView = editor.TextArea.TextView;

		textView.EnsureVisualLines();

		Point inText = textView.GetVisualPosition(new TextViewPosition(line, column), VisualYPosition.LineMiddle) - textView.ScrollOffset;

		// The middle of the character, not its left edge.
		inText.X += 2.0;

		return textView.TranslatePoint(inText, editor);
	}

	/// <summary>
	/// Presses the left button over the text.
	/// </summary>
	/// <param name="editor">The editor.</param>
	/// <param name="clickCount">The click count of the press: 2 for the second press of a double click.</param>
	public static void Press(TextEditor editor, int clickCount = 1)
	{
		UIElement under = editor.TextArea.TextView;

		RaiseButton(under, Mouse.PreviewMouseDownEvent, clickCount);
		RaiseButton(under, Mouse.MouseDownEvent, clickCount);

		// The release only proves the fix while the text area holds the capture, as it does for a real press. The second press of a double click takes none here.
		if (clickCount == 1)
			Assert.AreSame(editor.TextArea, Mouse.Captured, "The text area takes the capture of the mouse on a press.");
	}

	/// <summary>
	/// Releases the left button over the text.
	/// </summary>
	/// <param name="editor">The editor.</param>
	public static void Release(TextEditor editor)
	{
		// While an element holds the capture it is the target of the release, wherever the pointer is.
		UIElement target = Mouse.Captured as UIElement ?? editor.TextArea.TextView;

		RaiseButton(target, Mouse.PreviewMouseUpEvent, 1);
		RaiseButton(target, Mouse.MouseUpEvent, 1);

		// A release that nobody handled leaves no capture behind.
		if (ReferenceEquals(Mouse.Captured, editor.TextArea))
			editor.TextArea.ReleaseMouseCapture();
	}

	/// <summary>
	/// Clicks: presses and releases the left button over the text.
	/// </summary>
	/// <param name="editor">The editor.</param>
	/// <param name="clickCount">The click count of the press.</param>
	public static void Click(TextEditor editor, int clickCount = 1)
	{
		Press(editor, clickCount);
		Release(editor);
	}

	/// <summary>
	/// Presses the left button over any element, as the input system raises it: the tunneling and the bubbling event of the press.
	/// </summary>
	/// <param name="element">The element under the pointer.</param>
	/// <param name="clickCount">The click count of the press: 2 for the second press of a double click.</param>
	public static void PressOn(UIElement element, int clickCount = 1)
	{
		RaiseButton(element, Mouse.PreviewMouseDownEvent, clickCount);
		RaiseButton(element, Mouse.MouseDownEvent, clickCount);
	}

	/// <summary>
	/// Moves the pointer over the text.
	/// </summary>
	/// <param name="editor">The editor.</param>
	public static void Move(TextEditor editor)
	{
		UIElement target = Mouse.Captured as UIElement ?? editor.TextArea.TextView;

		target.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount) { RoutedEvent = Mouse.PreviewMouseMoveEvent, Source = target });
		target.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount) { RoutedEvent = Mouse.MouseMoveEvent, Source = target });
	}

	// The click count has no public setter, so it is set as the input system sets it.
	private static readonly PropertyInfo s_clickCount = typeof(MouseButtonEventArgs).GetProperty(nameof(MouseButtonEventArgs.ClickCount))
		?? throw new MissingMemberException(nameof(MouseButtonEventArgs), nameof(MouseButtonEventArgs.ClickCount));

	private static void RaiseButton(UIElement target, RoutedEvent routedEvent, int clickCount)
	{
		var args = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = routedEvent, Source = target };

		s_clickCount.SetValue(args, clickCount);
		target.RaiseEvent(args);
	}
}
