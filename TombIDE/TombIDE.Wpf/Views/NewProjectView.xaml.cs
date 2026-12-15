using System.Windows.Controls;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The New Project page (plan step 5.2). The view model does the work; the name box takes the keyboard focus when the page opens, so that the user can type at once (design V03: only the Project name
/// box has the focus).
/// </summary>
public partial class NewProjectView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public NewProjectView()
		=> InitializeComponent();
}
