using System;
using System.Windows;
using System.Windows.Media;
using TombIDE.Presentation.Shell.Commands;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// Marks the part of a page where the keys of the page's commands work (<see cref="ShellPageCommands"/>): the list of levels says <c>levels.list</c>. The shell routes the keys of the whole
/// window, and the key of a page command (Delete, F2, Enter, Alt+Up) must not take the key of a text box or a button, so it is available only while the keyboard focus is inside the part
/// that carries its scope. The view says where; nothing in the view model knows about focus.
/// </summary>
public static class PageKeyScope
{
	/// <summary>Identifies the <c>Scope</c> attached property.</summary>
	public static readonly DependencyProperty ScopeProperty = DependencyProperty.RegisterAttached("Scope", typeof(string), typeof(PageKeyScope));

	/// <summary>
	/// Gets the key scope that an element carries.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>The scope, or <see langword="null"/>.</returns>
	public static string? GetScope(DependencyObject element)
		=> (string?)element.GetValue(ScopeProperty);

	/// <summary>
	/// Sets the key scope that an element carries.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <param name="value">The scope.</param>
	public static void SetScope(DependencyObject element, string? value)
		=> element.SetValue(ScopeProperty, value);

	/// <summary>
	/// Tells whether an element is inside a part of a page that carries a scope.
	/// </summary>
	/// <param name="element">The element, usually the one with the keyboard focus.</param>
	/// <param name="scope">The scope.</param>
	/// <returns><see langword="true"/> when the element or an element above it carries the scope.</returns>
	public static bool IsInScope(DependencyObject? element, string scope)
	{
		for (DependencyObject? current = element; current is not null; current = GetParent(current))
		{
			if (string.Equals(GetScope(current), scope, StringComparison.Ordinal))
				return true;
		}

		return false;
	}

	// A content element (a run of text) has no visual parent, and a popup is in the logical tree of its owner only.
	private static DependencyObject? GetParent(DependencyObject element)
		=> element is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(element) ?? LogicalTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
}
