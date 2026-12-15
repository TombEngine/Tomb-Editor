using System.Windows.Controls;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The content of the shared rename dialog (plan step 5.4): the name box takes the focus with the name selected, so that typing replaces it.
/// </summary>
public partial class RenameDialogView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public RenameDialogView()
		=> InitializeComponent();
}
