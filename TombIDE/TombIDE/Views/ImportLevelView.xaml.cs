using System.Windows.Controls;

namespace TombIDE.Views;

/// <summary>
/// The Import Level page. The view model does the work; the name box of <see cref="LevelNameFields"/> takes the keyboard focus, with the name selected, when the page is shown.
/// </summary>
public partial class ImportLevelView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public ImportLevelView()
		=> InitializeComponent();
}
