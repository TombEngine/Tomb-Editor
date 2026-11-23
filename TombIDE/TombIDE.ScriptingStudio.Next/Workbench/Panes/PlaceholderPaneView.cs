using System.Windows;
using System.Windows.Controls;

namespace TombIDE.ScriptingStudio.Workbench.Panes;

/// <summary>
/// The empty-state view of a pane whose slice is not built yet (plan phase 5). The slices of phase 7 replace it with the real view.
/// </summary>
internal sealed class PlaceholderPaneView : UserControl
{
	/// <summary>
	/// Initializes a new instance of the <see cref="PlaceholderPaneView"/> class.
	/// </summary>
	/// <param name="message">The text of the empty state.</param>
	public PlaceholderPaneView(string message)
	{
		// The panes inherit the text colour of the dock, but the control must name it: a UserControl has no colour of its own.
		SetResourceReference(ForegroundProperty, "Brush_Text");

		Content = new TextBlock
		{
			Text = message,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			TextWrapping = TextWrapping.Wrap,
			TextAlignment = TextAlignment.Center,
			Margin = new Thickness(12.0),
			Opacity = 0.8
		};
	}
}
