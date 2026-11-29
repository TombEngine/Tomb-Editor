using System.Windows;
using System.Windows.Controls;
using TombIDE.Presentation.Game;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The Launcher icon section of the Game page. An .ico file dropped on the section is used as if it was chosen with Change Icon....
/// </summary>
public partial class GameIconSectionView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public GameIconSectionView()
		=> InitializeComponent();

	private static string? GetDroppedFile(DragEventArgs e)
		=> e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] { Length: 1 } files && files[0].EndsWith(".ico", System.StringComparison.OrdinalIgnoreCase) ? files[0] : null;

	private void OnDragOver(object sender, DragEventArgs e)
	{
		e.Effects = GetDroppedFile(e) is not null ? DragDropEffects.Copy : DragDropEffects.None;
		e.Handled = true;
	}

	private void OnDrop(object sender, DragEventArgs e)
	{
		if (GetDroppedFile(e) is { } file && DataContext is LauncherIconSectionViewModel icon)
			_ = icon.ChooseFileAsync(file);

		e.Handled = true;
	}
}
