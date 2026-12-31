using System.Windows.Controls;

namespace TombIDE.ScriptingStudio.Features.References;

/// <summary>
/// The References pane: a header with the symbol and the count, and the grouped results. The view model owns everything; the view only holds the XAML.
/// </summary>
internal sealed partial class ReferencesView : UserControl
{
	/// <summary>
	/// Initializes a new instance of the <see cref="ReferencesView"/> class.
	/// </summary>
	/// <param name="viewModel">The view model.</param>
	public ReferencesView(ReferencesViewModel viewModel)
	{
		InitializeComponent();

		DataContext = viewModel;
	}
}
