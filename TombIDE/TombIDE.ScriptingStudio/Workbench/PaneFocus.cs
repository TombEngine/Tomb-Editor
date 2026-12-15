using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// Names the control of a pane that takes the keyboard focus when a command or a key moves the focus into the pane (the tree of the Explorer, the list of the Problems, the box of
/// the search): the first control of a pane is a toolbar button, and a person who works with the keyboard wants the list.
/// </summary>
internal static class PaneFocus
{
	/// <summary>
	/// Identifies the attached property that marks the control that a pane focuses first.
	/// </summary>
	public static readonly DependencyProperty IsTargetProperty = DependencyProperty.RegisterAttached("IsTarget", typeof(bool), typeof(PaneFocus), new PropertyMetadata(false));

	/// <summary>
	/// Gets whether a control is the one that its pane focuses first.
	/// </summary>
	/// <param name="element">The control.</param>
	/// <returns><see langword="true"/> when it is.</returns>
	public static bool GetIsTarget(DependencyObject element)
		=> (bool)element.GetValue(IsTargetProperty);

	/// <summary>
	/// Sets whether a control is the one that its pane focuses first.
	/// </summary>
	/// <param name="element">The control.</param>
	/// <param name="value">Whether it is.</param>
	public static void SetIsTarget(DependencyObject element, bool value)
		=> element.SetValue(IsTargetProperty, value);

	/// <summary>
	/// Moves the keyboard focus into the content of a pane: to the control marked as the target, or to the first control that takes the focus.
	/// </summary>
	/// <param name="content">The content of the pane.</param>
	/// <returns><see langword="true"/> when a control took the focus.</returns>
	public static bool FocusIn(UIElement content)
	{
		if (FindTarget(content) is { } target)
		{
			if (target.Focus())
				return true;

			if (target.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)))
				return true;
		}

		return content.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
	}

	/// <summary>
	/// Finds the control that a pane focuses first.
	/// </summary>
	/// <param name="root">The content of the pane.</param>
	/// <returns>The control, or <see langword="null"/> when the pane marks none that is shown.</returns>
	public static UIElement? FindTarget(DependencyObject root)
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);

			if (child is UIElement { IsVisible: true, IsEnabled: true } element && GetIsTarget(element))
				return element;

			if (FindTarget(child) is { } inner)
				return inner;
		}

		return null;
	}
}
