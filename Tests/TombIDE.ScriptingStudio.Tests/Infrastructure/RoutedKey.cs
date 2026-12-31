using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using TestSupport;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// A key press raised on an element of the studio, so the key router and the handlers of the controls see it as they see a key of the user.
/// </summary>
/// <remarks>
/// The modifiers belong to the keyboard device of the event, as they do for a key of the user. The key state of the thread is no place for them: Windows updates it from the real keyboard,
/// so what a test writes there does not always hold until the key is read.
/// </remarks>
internal static class RoutedKey
{
	/// <summary>
	/// Raises the preview of a key down on an element.
	/// </summary>
	/// <param name="target">The element that has the focus in the test.</param>
	/// <param name="key">The key.</param>
	/// <param name="control">Whether Control is held.</param>
	/// <returns><see langword="true"/> when something handled the key.</returns>
	public static bool Preview(UIElement target, Key key, bool control)
	{
		PresentationSource? source = PresentationSource.FromVisual(target);
		using var fallback = source is null ? new HwndSource(new HwndSourceParameters("key-press")) : null;
		PresentationSource presentation = source ?? fallback ?? throw new InvalidOperationException("No presentation source.");
		KeyEventArgs args = SyntheticKeyEvents.KeyDown(presentation, key, control ? ModifierKeys.Control : ModifierKeys.None);

		target.RaiseEvent(args);

		return args.Handled;
	}
}
