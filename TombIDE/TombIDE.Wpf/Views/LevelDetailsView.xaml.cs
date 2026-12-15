using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TombIDE.Presentation.LevelManager;
using TombLib.WPF;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The details pane of the Level Manager (plan step 6.2). The view model does the work; the code behind has only what the view itself must handle: a double click on a resource opens it, and the
/// right button selects the resource under the pointer before its menu opens.
/// </summary>
public partial class LevelDetailsView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public LevelDetailsView()
		=> InitializeComponent();

	private void OnResourceDoubleClick(object sender, MouseButtonEventArgs e)
	{
		// Only a double click on a file opens it: a group row expands and collapses.
		if (e.OriginalSource is DependencyObject source && source.FindAncestorOrSelf<TreeViewItem>() is { DataContext: LevelResourceViewModel resource } && DataContext is LevelDetailsViewModel model && model.OpenResourceCommand.CanExecute(resource))
		{
			model.OpenResourceCommand.Execute(resource);

			e.Handled = true;
		}
	}

	private void OnResourceRightButtonDown(object sender, MouseButtonEventArgs e)
	{
		if (e.OriginalSource is DependencyObject source && source.FindAncestorOrSelf<TreeViewItem>() is { } item)
		{
			item.IsSelected = true;

			_ = item.Focus();
		}
	}
}
