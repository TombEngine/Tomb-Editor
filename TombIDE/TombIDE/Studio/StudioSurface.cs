using DarkUI.WPF.Extensions;
using System.Windows;
using System.Windows.Controls;

namespace TombIDE.Studio;

/// <summary>
/// The panel that shows the Scripting Studio of a session: a border that fills the Script mode and holds the studio as its child. The type is the marker that tells the shell that the
/// keyboard focus is inside a studio (<see cref="StudioFocus"/>), where the keys of the studio take the place of the keys of the shell.
/// </summary>
public sealed class StudioSurface : Border
{
	/// <summary>
	/// Finds the surface that holds an element, if any.
	/// </summary>
	/// <param name="element">The element, usually the one with the keyboard focus.</param>
	/// <returns>The surface, or <see langword="null"/> when the element is not inside a studio.</returns>
	public static StudioSurface? FindAbove(DependencyObject? element)
		=> element.FindAncestorOrSelf<StudioSurface>();
}
