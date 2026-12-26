using System;
using System.Collections.Generic;
using System.Windows;
using TombIDE.ScriptingStudio.Workbench.Panes;

namespace TombIDE.ScriptingStudio.Features.FindInFiles;

/// <summary>
/// Puts Find in Files into its pane, and ends the views that it made with the project scope.
/// </summary>
internal sealed class FindInFilesPaneContributor(FindInFilesViewModel viewModel) : IStudioPaneContributor, IDisposable
{
	private readonly List<FindInFilesView> _views = [];

	/// <inheritdoc/>
	public string PaneId => StudioPaneIds.FindInFiles;

	/// <inheritdoc/>
	public UIElement CreateContent()
	{
		var view = new FindInFilesView(viewModel);

		_views.Add(view);

		return view;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		foreach (FindInFilesView view in _views)
			view.Dispose();

		_views.Clear();
	}
}
