using System.Windows.Controls;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The head of a section of the Game page: its title, the guide and the details.
/// </summary>
public partial class GameSectionHeader : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public GameSectionHeader()
		=> InitializeComponent();

	/// <summary>
	/// Puts the keyboard focus on the title, which a screen reader then announces as the heading.
	/// </summary>
	/// <returns><see langword="true"/> when the title took the focus.</returns>
	public bool FocusTitle()
		=> TitleText.Focus();
}
