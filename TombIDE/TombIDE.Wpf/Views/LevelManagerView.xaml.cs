using System.Windows.Controls;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The Level Manager (plan step 6): the heading, the list of levels and the details of the selected one. The view models do the work; the view has no code of its own.
/// </summary>
public partial class LevelManagerView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public LevelManagerView()
		=> InitializeComponent();
}
