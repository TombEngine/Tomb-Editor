using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TombIDE.Presentation.PluginManager;
using TombLib.WPF;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The list pane of the Plugin Manager (plan step 7.1). The view model does the work; the code behind has only what the view itself must handle: the right button that selects the row under the
/// pointer (the menu acts on the selected plugin), and the drop of a .zip archive or a folder on the pane, which installs it.
/// </summary>
public partial class PluginListView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public PluginListView()
		=> InitializeComponent();

	private PluginListViewModel? Model => DataContext as PluginListViewModel;

	private void OnListRightButtonDown(object sender, MouseButtonEventArgs e)
	{
		if (e.OriginalSource is DependencyObject source && source.FindAncestorOrSelf<ListBoxItem>() is { } item)
		{
			item.IsSelected = true;

			_ = item.Focus();
		}
	}

	// Files and folders are dropped from the file explorer; what is dragged here is accepted while no operation runs.
	private void OnDragOver(object sender, DragEventArgs e)
	{
		e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) && Model is { IsBusy: false, IsSupported: true } ? DragDropEffects.Copy : DragDropEffects.None;
		e.Handled = true;
	}

	private async void OnDrop(object sender, DragEventArgs e)
	{
		if (Model is not { } model || e.Data.GetData(DataFormats.FileDrop) is not string[] paths)
			return;

		e.Handled = true;

		await model.InstallDroppedAsync(paths);
	}
}
