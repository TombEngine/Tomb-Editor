using AvalonDock.Layout;
using Nickelony.Toolkit.Docking;
using Nickelony.Toolkit.Docking.AvalonDock.Wpf;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombLib.Extensions.Wpf;
using TombLib.Workbench.Wpf.Extensions.Panels;

namespace TombIDE.ScriptingStudio.Workbench.Panes;

/// <summary>
/// The panels of the extensions as panes in the dock of the project, each with a content of its own for this project.
/// </summary>
/// <remarks>
/// <para>
/// A layout shows such a pane only when it names it, so the built-in layouts have none, and the layouts of the user keep them.
/// </para>
/// <para>
/// The presenter drops a pane that a layout names and nobody offers. For the pane of an extension that is installed but does not run, it gets an empty one, which is hidden and keeps the place. The layout that is captured
/// marks the pane when it was shown (<see cref="ExtensionPaneText"/>), so it is shown again once its extension runs. The pane of an extension that is not installed any more goes.
/// </para>
/// </remarks>
/// <param name="layouts">Knows the dock.</param>
/// <param name="registry">Takes the panes.</param>
/// <param name="project">The project.</param>
/// <param name="panels">The panels of the extensions, or <see langword="null"/> when the program of the studio has none.</param>
internal sealed class ExtensionPanes(StudioLayoutService layouts, IStudioPaneRegistry registry, ProjectScope project, ExtensionPanels? panels = null) : IStudioPanes, IStudioStartupStep, IStudioStopStep, ILayoutPanes
{
	private readonly Dictionary<string, ExtensionContent> _contents = new(StringComparer.Ordinal);

	// The panes that only keep the place of one whose extension does not run, and those of them that the layout in force shows.
	private readonly HashSet<string> _places = new(StringComparer.Ordinal);
	private readonly HashSet<string> _waiting = new(StringComparer.Ordinal);

	private StudioDock? _dock;
	private bool _isRestoring;

	/// <inheritdoc/>
	public event EventHandler? Changed;

	/// <inheritdoc cref="IStudioStartupStep.Stage"/>
	public StudioStage Stage => StudioStage.Modules;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		if (panels is null || layouts.Dock is not { } dock)
			return Task.CompletedTask;

		_dock = dock;
		dock.LayoutPanes = this;

		DockWithoutFocus.Run(dock.Manager, () =>
		{
			foreach (ExtensionPanelEntry entry in panels.All)
				Add(dock, entry);
		});

		Follow(dock);

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public Task StopAsync(CancellationToken cancellationToken)
	{
		foreach (ExtensionContent content in _contents.Values)
			content.End();

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public bool IsShown(string id)
		=> _contents.ContainsKey(id) && _dock?.Presenter.IsPanelVisible(id) == true;

	/// <inheritdoc/>
	public void Show(string id)
	{
		if (_dock is not { } dock || !_contents.ContainsKey(id))
			return;

		DockWithoutFocus.Run(dock.Manager, () =>
		{
			dock.Presenter.ShowPanel(id);
			_ = dock.SelectPane(id);
		});
	}

	/// <inheritdoc/>
	public void Hide(string id)
	{
		if (IsShown(id))
			_dock?.Presenter.HidePanel(id);
	}

	/// <inheritdoc/>
	public string Mark(string captured)
		=> _waiting.Count == 0 ? captured : ExtensionPaneText.ChangeIds(captured, id => _waiting.Contains(id) ? id + ExtensionPanelEntry.WaitingMark : id);

	/// <inheritdoc/>
	/// <remarks>The contents are out of the dock meanwhile: one that throws while it is hidden would end the work in the middle.</remarks>
	public void Restore(string text, Action<string> restore)
	{
		if (_dock is not { } dock)
			return;

		Dictionary<string, ExtensionPaneName> named = ExtensionPaneText.Read(text).DistinctBy(static pane => pane.Id).ToDictionary(static pane => pane.Id, StringComparer.Ordinal);

		if (_contents.Count + _places.Count + named.Count == 0)
		{
			restore(text);
			return;
		}

		_isRestoring = true;

		foreach (ExtensionContent content in _contents.Values)
			content.Suspend();

		try
		{
			// The presenter has a place to find for a pane that it does not have yet, and for one that the text does not name.
			if (named.Count == _contents.Count + _places.Count && _contents.Keys.Concat(_places).All(named.ContainsKey))
				Change();
			else
				DockDirection.Keep(dock.Manager, Change);

			Follow(dock);
		}
		finally
		{
			_isRestoring = false;

			foreach (ExtensionContent content in _contents.Values)
				content.Resume();
		}

		RaiseChanged();

		void Change()
		{
			DockWithoutFocus.Run(dock.Manager, () => AddPlaces(dock.Presenter, named.Values));
			restore(named.Values.Any(static pane => pane.IsWaiting) ? ExtensionPaneText.ChangeIds(text, ExtensionPanelEntry.RemoveMark) : text);
			DockWithoutFocus.Run(dock.Manager, () => ShowNamed(dock.Presenter, named));
		}
	}

	private void Add(StudioDock dock, ExtensionPanelEntry entry)
	{
		ExtensionPanel panel = entry.Panel;
		ExtensionContent content = entry.CreateContent(project.Source.ProjectRoot);

		_contents.Add(entry.Id, content);
		content.Suspend();

		_ = registry.Register(new StudioPaneDefinition(entry.Id, panel.Title, () => content)
		{
			Side = panel.Side switch
			{
				PanelSide.Left => DockedPanelSide.Left,
				PanelSide.Bottom => DockedPanelSide.Bottom,
				_ => DockedPanelSide.Right
			},
			Size = panel.Side is PanelSide.Bottom ? panel.Size.Height : panel.Size.Width
		});

		dock.Presenter.HidePanel(entry.Id);
		content.Resume();
	}

	private void AddPlaces(EditorAvalonDockPresenter presenter, IEnumerable<ExtensionPaneName> named)
	{
		foreach (ExtensionPaneName pane in named.Where(pane => !_contents.ContainsKey(pane.Id) && panels?.IsInstalled(pane.Id) == true && _places.Add(pane.Id)))
		{
			presenter.AddPanel(new DockedPanel { Id = pane.Id, Title = pane.Title ?? pane.Id, Content = new Border() });
			presenter.HidePanel(pane.Id);
		}
	}

	// The presenter has also shown the panes that the layout does not name.
	private void ShowNamed(EditorAvalonDockPresenter presenter, Dictionary<string, ExtensionPaneName> named)
	{
		_waiting.Clear();

		foreach (string id in _contents.Keys)
		{
			if (!named.TryGetValue(id, out ExtensionPaneName pane))
				presenter.HidePanel(id);
			else if (pane.IsWaiting)
				presenter.ShowPanel(id);
		}

		foreach (string id in _places)
		{
			if (named.TryGetValue(id, out ExtensionPaneName pane) && (pane.IsWaiting || presenter.IsPanelVisible(id)))
				_ = _waiting.Add(id);

			presenter.HidePanel(id);
		}
	}

	// The user can hide a pane with its own button. A restore makes the panes of the dock anew.
	private void Follow(StudioDock dock)
	{
		foreach (LayoutAnchorable pane in dock.Manager.Layout.Descendents().OfType<LayoutAnchorable>().Where(pane => _contents.ContainsKey(pane.ContentId ?? string.Empty)))
		{
			pane.PropertyChanged -= HandlePaneChanged;
			pane.PropertyChanged += HandlePaneChanged;
		}
	}

	private void HandlePaneChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(LayoutAnchorable.IsHidden))
			RaiseChanged();
	}

	private void RaiseChanged()
	{
		if (!_isRestoring)
			Changed?.Invoke(this, EventArgs.Empty);
	}
}
