using System.Windows.Controls;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The Plugin Manager (plan step 7.1): the heading, the list of plugins and the details of the selected one. The view models do the work; the view has no code of its own.
/// </summary>
public partial class PluginManagerView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public PluginManagerView()
		=> InitializeComponent();
}
