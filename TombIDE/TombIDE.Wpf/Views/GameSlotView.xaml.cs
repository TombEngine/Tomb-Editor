using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombIDE.Presentation.Game;

namespace TombIDE.Wpf.Views;

/// <summary>
/// One picture of the Game page. A picture dropped on its preview is used as if it was chosen with Change Picture..., with the same checks; while a file is dragged over the preview that would take
/// it, the preview has the highlight edge (design U11).
/// </summary>
public partial class GameSlotView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public GameSlotView()
		=> InitializeComponent();

	private static string? GetDroppedFile(DragEventArgs e)
		=> e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] { Length: 1 } files ? files[0] : null;

	private void OnDragOver(object sender, DragEventArgs e)
	{
		bool accepts = GetDroppedFile(e) is not null && DataContext is ImageSlotViewModel;

		e.Effects = accepts ? DragDropEffects.Copy : DragDropEffects.None;
		e.Handled = true;

		DropEdge.Visibility = accepts ? Visibility.Visible : Visibility.Collapsed;
	}

	private void OnDragLeave(object sender, DragEventArgs e)
		=> DropEdge.Visibility = Visibility.Collapsed;

	private void OnDrop(object sender, DragEventArgs e)
	{
		DropEdge.Visibility = Visibility.Collapsed;

		if (GetDroppedFile(e) is { } file && DataContext is ImageSlotViewModel slot)
			_ = slot.ChooseFileAsync(file);

		e.Handled = true;
	}

	// A choice in the menu of the chip closes the menu.
	private void OnMenuItemClick(object sender, RoutedEventArgs e)
		=> Chip.IsOpen = false;
}
