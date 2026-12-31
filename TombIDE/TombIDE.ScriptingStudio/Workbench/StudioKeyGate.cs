using System.Windows;
using System.Windows.Input;
using TombLib.Workbench.Wpf.Extensions.Panels;
using TombLib.Workbench.Wpf.Input;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// The rules of the studio that run before its key bindings see a key: the content of an extension keeps the keys that it types and edits with (<see cref="ExtensionContent.TakesKey"/>), and a control that uses Ctrl+PageUp and
/// Ctrl+PageDown itself keeps them, while everywhere else they switch the tab.
/// </summary>
/// <remarks>
/// A control claims the two keys with <see cref="SetKeepsPageKeys"/> on itself or on a parent, which its children inherit; the Script Catalog does, because the category box cycles
/// the categories on them. The rule reads the element that the key came from and the one that has the keyboard focus: for a floating dock window, WPF first raises the key on the
/// element that hosts the window, which is above the control.
/// </remarks>
internal sealed class StudioKeyGate : IWorkbenchKeyGate
{
	/// <summary>
	/// Identifies the attached property that tells a control and its children that Ctrl+PageUp and Ctrl+PageDown belong to them.
	/// </summary>
	public static readonly DependencyProperty KeepsPageKeysProperty = DependencyProperty.RegisterAttached(
		"KeepsPageKeys",
		typeof(bool),
		typeof(StudioKeyGate),
		new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

	/// <summary>
	/// Sets whether a control and its children use Ctrl+PageUp and Ctrl+PageDown themselves.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <param name="value"><see langword="true"/> when the keys belong to the control.</param>
	public static void SetKeepsPageKeys(DependencyObject element, bool value)
		=> element.SetValue(KeepsPageKeysProperty, value);

	/// <summary>
	/// Gets whether a control uses Ctrl+PageUp and Ctrl+PageDown itself, by its own setting or its parent's.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns><see langword="true"/> when the keys belong to the control.</returns>
	public static bool GetKeepsPageKeys(DependencyObject element)
		=> (bool)element.GetValue(KeepsPageKeysProperty);

	/// <inheritdoc/>
	public KeyGateDecision Check(KeyEventArgs e)
	{
		if (ExtensionContent.TakesKey(e, Keyboard.FocusedElement as DependencyObject))
			return KeyGateDecision.Ignore;

		if (e.Key is not (Key.PageUp or Key.PageDown) || e.KeyboardDevice.Modifiers != ModifierKeys.Control)
			return KeyGateDecision.Dispatch;

		return KeepsPageKeys(e.OriginalSource) || KeepsPageKeys(Keyboard.FocusedElement) ? KeyGateDecision.Ignore : KeyGateDecision.Dispatch;
	}

	private static bool KeepsPageKeys(object? element)
		=> element is DependencyObject target && GetKeepsPageKeys(target);
}
