using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Icons;

namespace TombIDE.ScriptingStudio.StatusBar;

/// <summary>
/// Makes the items of the status bar in one look: a text item and a flat button item with the same padding, so the items sit on a common height with even
/// spacing. A button has no border and no fill until the pointer is over it.
/// </summary>
internal static class StatusBarItems
{
	private const double ItemPadding = 8.0;

	/// <summary>
	/// Makes a text item.
	/// </summary>
	/// <param name="isVisible">Whether the item shows from the start.</param>
	/// <returns>The text block.</returns>
	public static TextBlock CreateText(bool isVisible = true)
		=> new()
		{
			Margin = new Thickness(ItemPadding, 0.0, ItemPadding, 0.0),
			VerticalAlignment = VerticalAlignment.Center,
			Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed
		};

	/// <summary>
	/// Makes a flat button item that fills the height of the bar.
	/// </summary>
	/// <param name="content">The content of the button, or <see langword="null"/> for none yet.</param>
	/// <returns>The button.</returns>
	public static Button CreateButton(object? content = null)
	{
		var button = new Button
		{
			Content = content,
			Padding = new Thickness(ItemPadding, 0.0, ItemPadding, 0.0),
			VerticalAlignment = VerticalAlignment.Stretch
		};

		button.SetResourceReference(FrameworkElement.StyleProperty, "StatusBarButton");

		// The style takes the text color of the bar through a binding to the status bar above the button. In the studio that binding reports no source for these buttons (binding error 4, "Cannot find source
		// for binding with reference ... AncestorType='System.Windows.Controls.Primitives.StatusBar'"), probably because a built item that is the content of a presenter has no logical parent, and the
		// button then kept the default black on every theme. So the button names the text color of the bar itself, the key that the bar takes its own from.
		button.SetResourceReference(Control.ForegroundProperty, StatusBarSurface.ForegroundKey);

		return button;
	}

	/// <summary>
	/// Makes a flat button item that shows an icon and a count.
	/// </summary>
	/// <param name="icon">The icon.</param>
	/// <param name="count">The text that shows the count.</param>
	/// <returns>The button.</returns>
	public static Button CreateCounter(StudioIcon icon, out TextBlock count)
	{
		count = new TextBlock { Margin = new Thickness(5.0, 0.0, 0.0, 0.0), VerticalAlignment = VerticalAlignment.Center };

		var panel = new StackPanel { Orientation = Orientation.Horizontal };

		panel.Children.Add(new StudioIconImage { Icon = icon, VerticalAlignment = VerticalAlignment.Center });
		panel.Children.Add(count);

		return CreateButton(panel);
	}
}
