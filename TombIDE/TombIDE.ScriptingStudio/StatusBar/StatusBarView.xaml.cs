using DarkUI.WPF;
using System.Windows.Controls;
using TombLib.WPF.Theming;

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

		_ = ThemeTokens.WhenChanged(this, UpdateSurface);
	}

	/// <summary>
	/// The least contrast between the panel surface and the status bar of the shell below this bar for the two to read as two bars.
	/// </summary>
	internal const double MinimumContrastToTheShellBar = 1.1;

	// The bar of the document takes the panel surface; where that is hardly apart from the bar of the shell (every built-in theme: the bar of the shell is the surface itself, and a flat theme
	// draws both alike) it takes the raised surface, which differs visibly on all five built-in themes (1.6 to 2.9 to the shell bar), so that the two bars say that they show different things.
	private void UpdateSurface()
	{
		bool apart = ColorContrast.GetRatio(ThemeTokens.Color("Color_Surface", this), ThemeTokens.Color("Color_StatusBar_Background", this)) >= MinimumContrastToTheShellBar;

		Bar.SetResourceReference(Control.BackgroundProperty, apart ? "Brush_Surface" : "Brush_Surface_Raised");
	}
}
