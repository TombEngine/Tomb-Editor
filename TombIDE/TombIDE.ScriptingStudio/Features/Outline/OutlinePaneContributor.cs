using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Features.Results;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Features.Outline;

/// <summary>
/// Puts the Outline into its pane: the toolbar of catalog commands (expand all, collapse all), the filter box and the tree, over an empty state that shows while the
/// active document has no symbol.
/// </summary>
internal sealed class OutlinePaneContributor(OutlineViewModel viewModel, StudioSurfaceHost surfaces, ILocalizationService localization) : IStudioPaneContributor
{
	/// <inheritdoc/>
	public string PaneId => StudioPaneIds.Outline;

	/// <inheritdoc/>
	public UIElement CreateContent()
	{
		var tree = new ResultTreeView(viewModel.Tree, surfaces.CreateToolbar(OutlineCommands.ToolbarName), hasFilter: true, localization["~TombIDE.Outline.FilterTip"], localization["~TombIDE.Search.Clear"], activatesOnClick: true);

		var empty = new TextBlock
		{
			Text = viewModel.EmptyText,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(12),
			Opacity = 0.6
		};

		empty.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding(nameof(OutlineViewModel.IsEmpty)) { Source = viewModel, Converter = new System.Windows.Controls.BooleanToVisibilityConverter() });

		var host = new Grid();

		host.Children.Add(tree);
		host.Children.Add(empty);

		return host;
	}
}
