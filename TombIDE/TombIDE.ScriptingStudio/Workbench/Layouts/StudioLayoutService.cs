using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.Docking;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombLib.Workbench.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Workbench.Layouts;

/// <summary>
/// Applies the named layouts to the dock of one project and knows which of them is in force there: switch, reset, save under a name, delete. The window attaches its dock
/// once it is built; before that, nothing applies.
/// </summary>
/// <remarks>
/// <para>
/// A switch keeps what the user arranged in the layout it leaves when that is a layout of the user, and applies the other as a restore does
/// (the open tabs move into the saved groups, the panels stand where the text puts them). A built-in layout keeps what the studio made, so
/// choosing it again, or Reset Layout, brings back a panel the user hid or moved. Reset applies the layout in force again, and a saved layout
/// comes back as it was last kept.
/// </para>
/// <para>
/// A saved text that the dock cannot read is logged and the dock stays as it was; the call answers <see langword="false"/>. The service belongs to
/// the UI thread.
/// </para>
/// </remarks>
internal sealed class StudioLayoutService(
	NamedLayoutStore layouts,
	ScriptCatalogCapability catalogs,
	IMessageBoxService messages,
	ILocalizationService localization,
	ILogger<StudioLayoutService> logger)
{
	private StudioDock? _dock;
	private CatalogSlotUndo? _slotUndo;
	private string _activeName = StudioLayoutPresets.DefaultName;

	/// <summary>
	/// Occurs when the layout in force changed or a layout was saved or deleted.
	/// </summary>
	public event EventHandler? Changed;

	/// <summary>
	/// Gets the layouts that the View menu lists, which every open studio shares.
	/// </summary>
	public NamedLayoutStore Layouts => layouts;

	/// <summary>
	/// Gets a value indicating whether the window attached its dock, so a layout can be applied.
	/// </summary>
	public bool IsAttached => _dock is not null;

	/// <summary>
	/// Gets the dock the layouts are applied to, or <see langword="null"/> before the window is built.
	/// </summary>
	public StudioDock? Dock => _dock;

	/// <summary>
	/// Gets the name of the layout in force in this studio: the default one when the layout was deleted, which another studio can do.
	/// </summary>
	public string ActiveName => layouts.Find(_activeName)?.Name ?? StudioLayoutPresets.DefaultName;

	/// <summary>
	/// Gives the service the dock of the window.
	/// </summary>
	/// <param name="dock">The dock.</param>
	public void Attach(StudioDock dock)
		=> _dock = dock;

	/// <summary>
	/// Makes a layout the one in force in this studio without a change of the dock, for the start of a project that puts its own arrangement there.
	/// </summary>
	/// <param name="name">The name of the layout.</param>
	/// <returns>The layout, or <see langword="null"/> when there is none of that name (the layout in force stays).</returns>
	public DockingNamedLayout? PutInForce(string name)
	{
		if (layouts.Find(name) is not { } layout)
			return null;

		_activeName = layout.Name;
		Changed?.Invoke(this, EventArgs.Empty);

		return layout;
	}

	/// <summary>
	/// Switches to another layout.
	/// </summary>
	/// <param name="name">The name of the layout.</param>
	/// <returns><see langword="true"/> when the layout is in force now.</returns>
	public bool Switch(string name)
	{
		if (_dock is null)
			return false;

		// Choosing the layout in force again restores it, so what stands now is not saved over it.
		if (!string.Equals(name, ActiveName, StringComparison.OrdinalIgnoreCase))
			KeepActive();

		if (PutInForce(name) is not { } layout)
			return false;

		layouts.RememberChoice(layout.Name);

		return Apply(layout);
	}

	/// <summary>
	/// Applies the layout in force again: a built-in layout as the studio makes it, a saved one as it was last kept.
	/// </summary>
	/// <returns><see langword="true"/> when the layout was applied.</returns>
	public bool Reset()
	{
		if (_dock is null || layouts.Find(ActiveName) is not { } layout)
			return false;

		bool applied = Apply(layout);

		Changed?.Invoke(this, EventArgs.Empty);

		return applied;
	}

	/// <summary>
	/// Asks for a name and saves the arrangement that stands now under it.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns><see langword="true"/> when the layout was saved.</returns>
	public async Task<bool> SaveAsAsync(CancellationToken cancellationToken = default)
	{
		if (_dock is null)
			return false;

		MessageBoxPromptResult answer = await messages
			.PromptAsync(
				localization["~TombIDE.Layouts.SaveAsPrompt"],
				localization["~TombIDE.Layouts.SaveAsCaption"],
				new MessageBoxPromptOptions { InitialValue = ActiveName },
				MessageBoxIcon.Question,
				cancellationToken)
			.ConfigureAwait(true);

		if (answer.Outcome != MessageBoxOutcome.OK || string.IsNullOrWhiteSpace(answer.Text))
			return false;

		string name = answer.Text.Trim();

		if (StudioLayoutPresets.IsBuiltIn(name))
		{
			await messages.ShowWarningAsync(localization.Format("~TombIDE.Layouts.BuiltInName", name), localization["~TombIDE.Layouts.SaveAsCaption"], cancellationToken).ConfigureAwait(true);

			return false;
		}

		(EditorLayoutState editors, string panels) = Capture(_dock);

		// Saving makes the new layout the one in force, and the layout that was in force keeps what the user arranged until now.
		KeepActive();

		if (!layouts.Save(name, editors, panels))
			return false;

		_ = PutInForce(name);
		layouts.RememberChoice(name);

		return true;
	}

	/// <summary>
	/// Deletes the layout in force after the user confirmed; the default layout takes its place.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns><see langword="true"/> when the layout was deleted.</returns>
	public async Task<bool> DeleteActiveAsync(CancellationToken cancellationToken = default)
	{
		string name = ActiveName;

		if (_dock is null || StudioLayoutPresets.IsBuiltIn(name))
			return false;

		bool confirmed = await messages
			.ConfirmAsync(localization.Format("~TombIDE.Layouts.DeletePrompt", name), localization["~TombIDE.Layouts.DeleteCaption"], isRisky: true, cancellationToken: cancellationToken)
			.ConfigureAwait(true);

		if (!confirmed || !layouts.Delete(name))
			return false;

		if (PutInForce(StudioLayoutPresets.DefaultName) is { } fallback)
			_ = Apply(fallback);

		return true;
	}

	/// <summary>
	/// Applies a layout to the dock, or leaves the dock as it is when the text cannot be read.
	/// </summary>
	/// <param name="layout">The layout.</param>
	/// <returns><see langword="true"/> when it was applied.</returns>
	public bool Apply(DockingNamedLayout layout)
		=> Apply(layout.Editors, layout.Panels, layout.Name);

	/// <summary>
	/// Applies a saved arrangement to the dock, or leaves the dock as it is when the text cannot be read.
	/// </summary>
	/// <param name="editors">The editor arrangement.</param>
	/// <param name="panels">The text of the panels.</param>
	/// <param name="description">What the arrangement is, for the log.</param>
	/// <returns><see langword="true"/> when it was applied.</returns>
	public bool Apply(EditorLayoutState editors, string panels, string description)
	{
		if (_dock is null)
			return false;

		try
		{
			// A language with no catalog has no pane for it: the catalog leaves the layout (the Outline takes its slot when it is not shown elsewhere).
			_slotUndo = null;

			if (catalogs.IsAvailable)
			{
				_dock.Apply(editors, panels);
			}
			else
			{
				CatalogSlotRewrite rewrite = CatalogSlotLayout.ReplaceCatalogWithOutline(panels, localization["~TombIDE.Panes.outline.Title"]);

				_dock.Apply(editors, rewrite.Panels);

				// A text that has no catalog already (a layout of the project that an older build saved) is put back into its canonical shape from the layout in force.
				_slotUndo = rewrite.Undo ?? FindCanonicalUndo();
			}

			return true;
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			logger.LogWarning(exception, "The layout '{Layout}' could not be applied; the dock stays as it is.", description);

			return false;
		}
	}

	/// <summary>
	/// Captures the arrangement that stands now in the shape it has for a language with a catalog: the change made for this project is undone first. This is what a layout of the
	/// user and the saved session of the project keep.
	/// </summary>
	/// <returns>The arrangement, or <see langword="null"/> before the window is built.</returns>
	public (EditorLayoutState Editors, string Panels)? Capture()
		=> _dock is null ? null : Capture(_dock);

	// What puts the catalog back into a text that has none: the catalog of the layout in force, in its place.
	private CatalogSlotUndo? FindCanonicalUndo()
		=> layouts.Find(ActiveName) is { } active ? CatalogSlotLayout.CreateUndo(active.Panels, localization["~TombIDE.Panes.outline.Title"]) : null;

	// A layout of the user in force takes what the user arranged since it was applied; a built-in layout takes nothing.
	private void KeepActive()
	{
		if (_dock is null || StudioLayoutPresets.IsBuiltIn(ActiveName))
			return;

		(EditorLayoutState editors, string panels) = Capture(_dock);

		layouts.Keep(ActiveName, editors, panels);
	}

	// A layout of the user is kept for every project, so what is saved has the shape it has for a language with a catalog: the change made for this project is undone first.
	private (EditorLayoutState Editors, string Panels) Capture(StudioDock dock)
	{
		(EditorLayoutState editors, string panels) = dock.Capture();

		return (editors, _slotUndo is { } undo ? CatalogSlotLayout.Restore(panels, undo) : panels);
	}
}
