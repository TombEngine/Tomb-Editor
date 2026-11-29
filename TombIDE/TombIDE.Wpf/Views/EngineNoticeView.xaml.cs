using System.Windows.Controls;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The notice of the Level Manager about the engine of the project (plan step 6.6, design V09): the notice frame with its icon, its sentence, and its button or link. The view model does the work.
/// </summary>
public partial class EngineNoticeView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public EngineNoticeView()
		=> InitializeComponent();
}
