using DarkUI.WPF;
using System.Windows.Controls;

namespace TombIDE.ScriptingStudio.StatusBar;

/// <summary>
/// The status bar of the workbench: the three zones over the segments of a <see cref="StatusBarService"/>.
/// </summary>
internal sealed partial class StatusBarView : UserControl
{
	/// <summary>
	/// Initializes a new instance of the <see cref="StatusBarView"/> class.
	/// </summary>
	/// <param name="service">The segments to show.</param>
	public StatusBarView(StatusBarService service)
	{
		InitializeComponent();

		DataContext = service;

		UpdateHoverOverlay();

		// The deferred call runs after the resources of the new theme are in, so the bar has the colors of the new editor.
		_ = ThemeTokens.WhenChanged(this, UpdateHoverOverlay, deferred: true);
	}

	// The hover fill of the palette (the text of the palette at a low opacity) is invisible when the bar takes the editor, which can be light under a palette whose text is light (Classic); the buttons of
	// this bar take the text color of the editor at a low opacity, whatever the theme.
	private void UpdateHoverOverlay()
		=> Bar.Resources[StatusBarSurface.HoverOverlayKey] = StatusBarSurface.CreateHoverOverlay(StatusBarSurface.Resolve(Bar).Foreground);
}
