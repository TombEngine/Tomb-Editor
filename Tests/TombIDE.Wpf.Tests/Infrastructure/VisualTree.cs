using System.Windows;
using System.Windows.Media;

namespace TombIDE.Wpf.Tests.Infrastructure;

/// <summary>
/// What the tests of the views share to look into a visual tree.
/// </summary>
internal static class VisualTree
{
	/// <summary>
	/// Finds every element of a type under a root, depth first.
	/// </summary>
	/// <typeparam name="T">The type of the elements.</typeparam>
	/// <param name="root">The root, which is not part of the result.</param>
	/// <returns>The elements, in the order of the tree.</returns>
	public static IEnumerable<T> FindAll<T>(DependencyObject root)
		where T : DependencyObject
	{
		for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, index);

			if (child is T match)
				yield return match;

			foreach (T deeper in FindAll<T>(child))
				yield return deeper;
		}
	}
}
