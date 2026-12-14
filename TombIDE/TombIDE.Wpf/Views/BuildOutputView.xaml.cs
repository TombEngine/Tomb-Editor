using System.Windows.Controls;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The Output pane of the build (plan step 6.5, design V16). The view model has the lines and the commands; the auto-scroll behavior of the XAML keeps the last line in sight while lines are added.
/// </summary>
public partial class BuildOutputView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public BuildOutputView()
		=> InitializeComponent();
}
