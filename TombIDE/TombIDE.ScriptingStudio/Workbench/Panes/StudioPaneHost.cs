using Nickelony.CodeKit.Documents.Views.Docking.AvalonDock.Wpf;
using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Workbench.Panes;

/// <summary>
/// Adds the panes of the language modules to the dock of the project (phase 5 review #8).
/// </summary>
/// <remarks>
/// <para>
/// A pane registered before the dock exists waits and is added when <see cref="Attach"/> runs (the pane commands of the window do that); a pane
/// registered later is added at once. Each pane gets a <c>view.pane.&lt;id&gt;</c> command, checked while the pane is visible. A pane is added beside its anchor when it has one and the
/// anchor is in the layout, else by side (see <see cref="StudioPaneDefinition.AnchorId"/>). The host belongs to the UI thread.
/// </para>
/// </remarks>
internal sealed class StudioPaneHost(CommandHost commands) : IStudioPaneRegistry
{
	private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);

	private StudioDock? _dock;

	/// <summary>
	/// Gets the ids of the panes that modules registered.
	/// </summary>
	public IReadOnlyCollection<string> Ids => _entries.Keys;

	/// <inheritdoc/>
	public IDisposable Register(StudioPaneDefinition pane)
	{
		ArgumentNullException.ThrowIfNull(pane);

		if (StudioPaneIds.All.Contains(pane.Id, StringComparer.Ordinal) || _entries.ContainsKey(pane.Id))
			throw new InvalidOperationException($"The pane '{pane.Id}' is registered already.");

		var entry = new Entry(pane);

		_entries[pane.Id] = entry;
		entry.Command = commands.Register("studio.pane." + pane.Id, [CreateCommand(pane, entry)]);

		if (_dock is { } dock)
			Add(entry, dock);

		return new Handle(this, entry);
	}

	/// <summary>
	/// Gives the host the dock of the window, and adds the panes that were registered before it existed.
	/// </summary>
	/// <param name="dock">The dock.</param>
	public void Attach(StudioDock dock)
	{
		_dock = dock;

		foreach (Entry entry in _entries.Values.Where(static entry => !entry.IsAdded))
			Add(entry, dock);
	}

	private void Add(Entry entry, StudioDock dock)
	{
		StudioPaneDefinition pane = entry.Definition;

		dock.Presenter.AddPanel(new DockedPanel
		{
			Id = pane.Id,
			Title = pane.Title,
			Content = pane.CreateContent(),
			Side = pane.Side,
			Size = pane.Size,
			AnchorId = pane.AnchorId,
			Relation = pane.Relation,
			MinWidth = 160.0,
			MinHeight = 100.0
		});

		entry.IsAdded = true;
	}

	private CommandDescriptor CreateCommand(StudioPaneDefinition pane, Entry entry)
		=> CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.ViewPanePrefix + pane.Id, CommandKind.Action, (_, _) =>
			{
				if (_dock is { } dock && entry.IsAdded)
				{
					if (dock.Presenter.IsPanelVisible(pane.Id))
						dock.Presenter.HidePanel(pane.Id);
					else
						dock.Presenter.ShowPanel(pane.Id);

					commands.RaiseStateChanged();
				}

				return Task.CompletedTask;
			})
			.WithTitle(pane.Title)
			.WithMenuPlacement("View")
			.WithChecked(() => entry.IsAdded && _dock?.Presenter.IsPanelVisible(pane.Id) == true);

	private sealed class Entry(StudioPaneDefinition definition)
	{
		public StudioPaneDefinition Definition { get; } = definition;

		public bool IsAdded { get; set; }

		public IDisposable? Command { get; set; }
	}

	private sealed class Handle(StudioPaneHost owner, Entry entry) : IDisposable
	{
		private bool _isDisposed;

		public void Dispose()
		{
			if (_isDisposed)
				return;

			_isDisposed = true;

			if (entry.IsAdded && owner._dock is { } dock)
				dock.Presenter.HidePanel(entry.Definition.Id);

			entry.Command?.Dispose();
			_ = owner._entries.Remove(entry.Definition.Id);
		}
	}
}
