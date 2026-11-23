using ICSharpCode.AvalonEdit;
using System.Windows;
using System.Windows.Input;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// Types and presses keys on an editor the way the keyboard does, so a test reaches the handlers a user reaches: the text
/// input events (which the completion and auto-closing hooks listen to) and the routed key events (which the popups and the
/// find bar listen to). The editor must be shown in a window for the key events, which need a presentation source.
/// </summary>
internal static class EditorInput
{
	/// <summary>
	/// Types text one character at a time, each as its own text input.
	/// </summary>
	/// <param name="editor">The editor.</param>
	/// <param name="text">The text to type.</param>
	public static void Type(TextEditor editor, string text)
	{
		foreach (char character in text)
			editor.TextArea.PerformTextInput(character.ToString());
	}

	/// <summary>
	/// Presses a key on the text area, with the preview and bubbling events of the key down.
	/// </summary>
	/// <param name="editor">The editor, shown in a window.</param>
	/// <param name="key">The key.</param>
	/// <returns><see langword="true"/> when a handler marked the key down as handled.</returns>
	public static bool Press(TextEditor editor, Key key)
	{
		PresentationSource source = PresentationSource.FromVisual(editor.TextArea)
			?? throw new InvalidOperationException("The editor must be shown in a window before keys are pressed.");

		KeyEventArgs preview = new(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };

		editor.TextArea.RaiseEvent(preview);

		if (preview.Handled)
			return true;

		KeyEventArgs down = new(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = Keyboard.KeyDownEvent };

		editor.TextArea.RaiseEvent(down);

		return down.Handled;
	}
}
