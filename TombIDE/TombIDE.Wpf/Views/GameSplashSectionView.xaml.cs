using System;
using System.Windows;
using System.Windows.Controls;
using TombIDE.Presentation.Game;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The Splash screen section of the Game page. A picture dropped on the preview is used as if it was chosen with Change Picture....
/// </summary>
public partial class GameSplashSectionView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public GameSplashSectionView()
		=> InitializeComponent();

	/// <summary>
	/// Puts the keyboard focus on the first control of the bars (Edit Splash Screen Bars of the Command Center).
	/// </summary>
	/// <returns><see langword="true"/> when a control took the focus.</returns>
	public bool FocusBars()
		=> TopBar.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.Next));

	private static string? GetDroppedFile(DragEventArgs e)
		=> e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] { Length: 1 } files ? files[0] : null;

	private void OnDragOver(object sender, DragEventArgs e)
	{
		e.Effects = GetDroppedFile(e) is not null ? DragDropEffects.Copy : DragDropEffects.None;
		e.Handled = true;

		PreviewFrame.BorderBrush = e.Effects == DragDropEffects.Copy ? (System.Windows.Media.Brush)FindResource("Brush_FocusHighlight") : (System.Windows.Media.Brush)FindResource("Brush_Border");
	}

	private void OnDrop(object sender, DragEventArgs e)
	{
		PreviewFrame.BorderBrush = (System.Windows.Media.Brush)FindResource("Brush_Border");

		if (GetDroppedFile(e) is { } file && DataContext is SplashSectionViewModel splash)
			_ = splash.Picture.ChooseFileAsync(file);

		e.Handled = true;
	}
}
