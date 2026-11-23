using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using TombIDE.ScriptingStudio.Features.Results;
using TombIDE.ScriptingStudio.Workbench.Panes;

namespace TombIDE.ScriptingStudio.Features.References;

/// <summary>
/// Puts the references into their pane: a status line, the grouped results tree, and an empty state while there is nothing to list.
/// </summary>
internal sealed class ReferencesPaneContributor(ReferencesViewModel viewModel) : IStudioPaneContributor
{
	/// <inheritdoc/>
	public string PaneId => StudioPaneIds.References;

	/// <inheritdoc/>
	public UIElement CreateContent()
	{
		var host = new Grid();

		host.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		host.RowDefinitions.Add(new RowDefinition());

		var status = new TextBlock { Margin = new Thickness(6, 3, 6, 3), TextTrimming = TextTrimming.CharacterEllipsis };

		status.SetBinding(TextBlock.TextProperty, new Binding(nameof(ReferencesViewModel.Status)) { Source = viewModel });
		status.SetBinding(FrameworkElement.ToolTipProperty, new Binding(nameof(ReferencesViewModel.Status)) { Source = viewModel });

		var tree = new ResultTreeView(viewModel.Tree, toolbar: null, hasFilter: false, filterTip: null, activatesOnClick: false);

		Grid.SetRow(tree, 1);

		var empty = new TextBlock
		{
			Text = viewModel.EmptyText,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(12),
			Opacity = 0.6,
			IsHitTestVisible = false
		};

		empty.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(ReferencesViewModel.IsEmpty)) { Source = viewModel, Converter = new BooleanToVisibilityConverter() });
		Grid.SetRow(empty, 1);

		host.Children.Add(status);
		host.Children.Add(tree);
		host.Children.Add(empty);

		return host;
	}
}
