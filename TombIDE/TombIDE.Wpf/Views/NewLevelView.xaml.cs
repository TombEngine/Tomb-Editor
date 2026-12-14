using System.Windows.Controls;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The New Level page (plan step 6.3). The view model does the work; the name box of <see cref="LevelNameFields"/> takes the keyboard focus, with the name selected, when the page is shown
/// (design V13: only the Level name box has the focus), so that typing replaces it.
/// </summary>
public partial class NewLevelView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public NewLevelView()
		=> InitializeComponent();
}
