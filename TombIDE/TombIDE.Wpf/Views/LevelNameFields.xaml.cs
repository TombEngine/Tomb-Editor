using System.Windows.Controls;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The name rows that the New Level and Import Level pages share: the level name, the check box of the custom data file name, and the name of the data file (plan step 6.3).
/// </summary>
public partial class LevelNameFields : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public LevelNameFields()
		=> InitializeComponent();

	/// <summary>Gets the box of the level name, which a page gives the keyboard focus when it is shown.</summary>
	public TextBox NameTextBox => NameBox;
}
