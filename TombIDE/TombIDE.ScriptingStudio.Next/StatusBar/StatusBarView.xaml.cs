using System.Windows.Controls;

namespace TombIDE.ScriptingStudio.StatusBar;

/// <summary>
/// The status bar of the workbench: the three zones over the segments of a <see cref="StatusBarService"/>.
/// </summary>
internal sealed partial class StatusBarView : UserControl
{
	/// <summary>
	/// Initializes a new instance of the <see cref="StatusBarView"/> class.
	/// </summary>
	/// <param name="service">The segments to show.</param>
	public StatusBarView(StatusBarService service)
	{
		InitializeComponent();

		DataContext = service;
	}
}
