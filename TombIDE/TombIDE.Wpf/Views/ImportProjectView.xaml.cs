using System.Windows.Controls;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The Import Project page (plan step 5.3). The view model does the work; the name box takes the keyboard focus, with the name selected, when the page is shown (design V05: only the Project name
/// box has the focus), so that typing replaces the name of the folder.
/// </summary>
public partial class ImportProjectView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public ImportProjectView()
		=> InitializeComponent();
}
