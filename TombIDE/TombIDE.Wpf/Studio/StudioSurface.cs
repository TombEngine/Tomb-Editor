using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TombIDE.Wpf.Studio;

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
	{
		for (DependencyObject? current = element; current is not null; current = GetParent(current))
		{
			if (current is StudioSurface surface)
				return surface;
		}

		return null;
	}

	// A content element (a run of text) has no visual parent, and a popup is in the logical tree of its owner only.
	private static DependencyObject? GetParent(DependencyObject element)
		=> element is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(element) ?? LogicalTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
}
