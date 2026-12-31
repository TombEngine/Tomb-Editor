using System.Windows.Controls;

namespace TombIDE.Views;

/// <summary>
/// The region of the shell that shows its notices: the update notice of the suite, then the notices of the page in front.
/// </summary>
public partial class NoticeRegionView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public NoticeRegionView()
		=> InitializeComponent();
}
