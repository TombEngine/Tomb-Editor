using System.Windows.Controls;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The details pane of the Plugin Manager (plan step 7.1): the banner, the compact header and the description of the selected plugin. The view model does the work; the view has no code of its own.
/// </summary>
public partial class PluginDetailsView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public PluginDetailsView()
		=> InitializeComponent();
}
