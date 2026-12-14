using System.Windows.Controls;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The Import Level page (plan step 6.3). The view model does the work; the name box of <see cref="LevelNameFields"/> takes the keyboard focus, with the name selected, when the page is shown (design V14).
/// </summary>
public partial class ImportLevelView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public ImportLevelView()
		=> InitializeComponent();
}
