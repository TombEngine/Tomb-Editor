using System.Windows.Controls;

namespace TombIDE.Views;

/// <summary>
/// The New Project page. The view model does the work; the name box takes the keyboard focus when the page opens, so that the user can type at once (only the Project name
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
