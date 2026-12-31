using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DarkUI.WPF.Extensions;

public static class TreeViewItemExtensions
{
	/// <summary>Gets the number of tree view items above the item: 0 for a top-level item and for an item that is not in a tree.</summary>
	public static int GetDepth(this TreeViewItem item)
	{
		TreeViewItem? parent = GetParentTreeViewItem(item);

		return parent is null ? 0 : GetDepth(parent) + 1;
	}

	/// <summary>Gets the tree view item that contains the item, or <see langword="null"/> for a top-level item and for an item that is not in a tree.</summary>
	public static TreeViewItem? GetParentTreeViewItem(TreeViewItem item)
	{
		DependencyObject? parent = VisualTreeHelper.GetParent(item);

		while (parent is not null and not (TreeViewItem or TreeView))
			parent = VisualTreeHelper.GetParent(parent);

		return parent as TreeViewItem;
	}
}
