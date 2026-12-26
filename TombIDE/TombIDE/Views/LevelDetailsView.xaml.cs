using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DarkUI.WPF.Extensions;
using TombIDE.Controls;
using TombIDE.Presentation.LevelManager;

namespace TombIDE.Views;

/// <summary>
/// The details pane of the Level Manager. The view model does the work; the code behind has only what the view itself must handle: a double click on a resource opens it, the
/// right button selects the resource under the pointer before its menu opens, and the menu offers the programs that the sidebar has at that moment.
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

	private async void OnResourceMenuOpening(object sender, ContextMenuEventArgs e)
	{
		if ((e.OriginalSource as DependencyObject)?.FindAncestorOrSelf<TreeViewItem>() is not { DataContext: LevelResourceViewModel resource, ContextMenu: { } menu }
			|| DataContext is not LevelDetailsViewModel model)
			return;

		await model.LoadResourceProgramsAsync();

		// One menu serves every resource, so the entries of the last time go.
		foreach (MenuItem old in menu.Items.OfType<MenuItem>().Where(static item => item.Tag is ResourceProgramViewModel).ToArray())
			menu.Items.Remove(old);

		foreach (ResourceProgramViewModel program in model.ResourcePrograms)
		{
			menu.Items.Add(new MenuItem
			{
				Tag = program,
				Header = new TextBlock { Text = program.Header },
				Icon = new ExecutableIconImage { IconSize = 16.0, LauncherPath = program.Path },
				Command = program.OpenCommand,
				CommandParameter = resource
			});
		}
	}
}
