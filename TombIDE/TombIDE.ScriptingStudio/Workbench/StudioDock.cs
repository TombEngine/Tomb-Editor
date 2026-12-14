using AvalonDock;
using AvalonDock.Controls;
using AvalonDock.Layout;
using DarkUI.WPF;
using DarkUI.WPF.AvalonDock;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Docking.AvalonDock.Wpf;
using Nickelony.Toolkit.EditorGroups;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Forms.Integration;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Icons;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.Wpf.Input;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// The docking surface of the studio: the CodeKit AvalonDock presenter over the editor layout, in the Tomb Editor docking look
/// (<see cref="DarkUIDockTheme"/>, plan T9), with its floating windows hooked once.
/// </summary>
/// <remarks>
/// <para>
/// Floating dock windows are top-level WPF windows outside the WinForms host. <see cref="WorkbenchKeyRouter.AttachFloatingWindows"/> is the
/// one mechanism that gives them the key bindings and the modeless keyboard interop of the host (plan section 7); the presenter's
/// <c>AttachWindow</c> hook stays unset, because the presenter calls it for restored windows too and a second wiring would attach each window
/// twice. The ghost window cleanup and the return of the focus to the editor are library duties; <c>GetFocusTarget</c> names the text area.
/// </para>
/// </remarks>
internal sealed class StudioDock : IDisposable
{
	/// <summary>The width that the flyout of the Script Catalog opens at when the pane has no docked size to take.</summary>
	public const double CatalogFlyoutWidth = 340.0;

	private static readonly ConditionalWeakTable<DockingManager, StudioDock> s_docks = [];

	private readonly IDisposable _floatingWindows;
	private readonly IDisposable _themeIcons;
	private readonly IDisposable _rescue;
	private readonly IDisposable _flyouts;
	private readonly AutoHideSides _autoHideSides;

	static StudioDock()
		=> EventManager.RegisterClassHandler(typeof(LayoutDocumentTabItem), UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(HandleHeaderPress));

	/// <summary>
	/// Initializes a new instance of the <see cref="StudioDock"/> class.
	/// </summary>
	/// <param name="documents">The documents whose layout the dock shows.</param>
	/// <param name="panes">The panes that the dock docks around the editor area.</param>
	/// <param name="router">The key router that serves the floating windows.</param>
	/// <param name="dispatcher">The UI dispatcher.</param>
	/// <param name="logger">The logger the presenter reports its faults to.</param>
	/// <param name="localization">The localization of the texts that the presenter shows itself (the tooltip of the pin).</param>
	/// <param name="tabMenu">Makes the context menu of a tab when its header is pressed, or <see langword="null"/> for none.</param>
	/// <param name="enableKeyboardInterop">
	/// Gives a floating window the keyboard of the WinForms host; <see langword="null"/> uses <see cref="ElementHost.EnableModelessKeyboardInterop"/>.
	/// </param>
	public StudioDock(
		DocumentSession documents,
		StudioPaneCatalog panes,
		WorkbenchKeyRouter router,
		IUiDispatcher dispatcher,
		ILogger<StudioDock> logger,
		ILocalizationService localization,
		Func<EditorTab, ContextMenu?>? tabMenu = null,
		Action<Window>? enableKeyboardInterop = null)
	{
		Documents = documents;

		var hooks = new EditorAvalonDockPresenterHooks
		{
			GetTitle = DocumentSession.GetTabTitle,
			// The tab shows the ToolTip of its LayoutDocument, which the presenter sets from this hook; the adapter's own tab style owns the tab, so no theme style is involved.
			GetTooltip = documents.GetTabToolTip,
			GetIcon = DocumentSession.GetIcon,
			GetContent = DocumentSession.GetContent,
			IsDirty = tab => documents.IsModified(tab.DocumentUri),
			GetFocusTarget = static tab => DocumentSession.GetView(tab)?.Editor.TextArea,
			GetContextMenu = tabMenu,
			GetPanelMenuIcon = GetPanelMenuIcon
		};

		// A pinned tab has no close button: its pin unpins it, and the tooltip and the accessible name of the pin are the label of the Unpin Tab command. The close
		// button of the other tabs takes the label of the Close command the same way.
		var options = new EditorAvalonDockPresenterOptions
		{
			UnpinLabel = localization["~TombIDE.Commands.tab.unpin"],
			CloseLabel = localization["~TombIDE.Commands.tab.close"],
			ShowDefaultPanelMenuIcons = true
		};

		Presenter = new EditorAvalonDockPresenter(documents.Layout, documents.Closer, dispatcher, hooks, options, logger);
		_themeIcons = ThemeTokens.WhenChanged(Manager, Presenter.Refresh, deferred: true);

		// The look of Tomb Editor's docking: the DarkUI theme and its splitter styles, which follow the palette.
		Manager.Theme = new DarkUIDockTheme();
		Manager.GridSplitterWidth = 4.0;
		Manager.GridSplitterHeight = 4.0;
		Manager.SetResourceReference(DockingManager.GridSplitterVerticalStyleProperty, "Dock_SplitterVertical");
		Manager.SetResourceReference(DockingManager.GridSplitterHorizontalStyleProperty, "Dock_SplitterHorizontal");

		// The tab titles and captions take the foreground that their tab or caption gives them (a selected tab on a light-on-dark selection), not the
		// one of the implicit DarkUI TextBlock style, which a style value would otherwise put over the inherited one.
		TextBlockForeground.SetInherit(Manager, true);

		_floatingWindows = router.AttachFloatingWindows(Manager, enableKeyboardInterop ?? (window => ElementHost.EnableModelessKeyboardInterop(window)));
		IReadOnlyList<DockedPanel> panels = panes.CreatePanels();

		foreach (DockedPanel panel in panels)
			Presenter.AddPanel(panel);

		_rescue = FloatingWindowRescuer.Attach(Manager);

		// A pane that is collapsed to the side bar opens at the size it had while docked; a pane with no size opens at the default of its side. The Script Catalog is a table.
		_flyouts = DockFlyoutSizing.Attach(Manager, overrides: static pane => pane.ContentId == StudioPaneIds.ScriptCatalog ? new DockFlyoutSizing.Override(PreferredWidth: CatalogFlyoutWidth) : null);
		_autoHideSides = new AutoHideSides(Manager);
		_autoHideSides.Remember();
		Manager.Loaded += (_, _) => _autoHideSides.Remember();

		// The header shows the unsaved marker of a tab, so a change of the document refreshes the tabs.
		documents.Coordinator.AttachedDocumentChanged += HandleDocumentChanged;

		// A double click on the header of a tab keeps it open, as in VS Code (see HandleHeaderPress, which serves the docked and the floating tabs of this manager).
		s_docks.Add(Manager, this);

		// A tab that moved and a panel that was docked or resized are one thing to the session: the arrangement changed.
		Manager.LayoutChanged += HandleArrangementChanged;
		documents.Layout.Changed += HandleArrangementChanged;
	}

	/// <summary>
	/// Gets the icon of an item of the menu of a panel. Hide shows the icon that the Close command has everywhere else, because the X of the panel runs Hide
	/// and the DarkUI menu has no Close item (Close answers it too, for a menu that adds one); the other items show the default glyphs of the library
	/// (<see cref="EditorAvalonDockPresenterOptions.ShowDefaultPanelMenuIcons"/>), which are drawn for the theme.
	/// </summary>
	/// <param name="kind">The item of the menu.</param>
	/// <returns>The image, or <see langword="null"/> for the glyph of the library.</returns>
	internal static ImageSource? GetPanelMenuIcon(DockedPanelMenuItemKind kind)
		=> kind is DockedPanelMenuItemKind.Close or DockedPanelMenuItemKind.Hide && StudioCommandIcons.Of(StudioCommandIds.TabClose) is { } icon ? IconSources.Load(icon) : null;

	/// <summary>
	/// Gets the documents whose layout the dock shows.
	/// </summary>
	public DocumentSession Documents { get; }

	/// <summary>
	/// Gets the presenter.
	/// </summary>
	public EditorAvalonDockPresenter Presenter { get; }

	/// <summary>
	/// Gets the docking manager, which goes into the workbench window.
	/// </summary>
	public DockingManager Manager => Presenter.Root;

	/// <summary>
	/// Makes a visible panel the selected tab of its group, without moving the keyboard focus (the output after a build).
	/// </summary>
	/// <param name="id">The id of the panel.</param>
	/// <returns>The panel, or <see langword="null"/> when there is no visible panel of that id.</returns>
	public LayoutAnchorable? SelectPane(string id)
	{
		LayoutAnchorable? anchorable = Manager.Layout?.Descendents().OfType<LayoutAnchorable>().FirstOrDefault(candidate => candidate.ContentId == id && !candidate.IsHidden);

		if (anchorable is not null)
			anchorable.IsSelected = true;

		return anchorable;
	}

	/// <summary>
	/// Selects a visible panel and moves the keyboard focus into its content, so a person who works with the keyboard reaches the pane (the key of the Explorer, the Problems and the Output).
	/// </summary>
	/// <param name="id">The id of the panel.</param>
	public void FocusPane(string id)
	{
		if (SelectPane(id) is not { } anchorable)
			return;

		anchorable.IsActive = true;

		// The pane marks the control that takes the focus (the list, the tree, the search box); one that marks none gives it to its first control.
		if (anchorable.Content is UIElement content)
			_ = content.Dispatcher.BeginInvoke(() => PaneFocus.FocusIn(content), DispatcherPriority.Input);
	}

	/// <summary>
	/// Gets the groups of panes that are docked in the window and show a pane now: the pane that is the selected tab of each group, where it is on the dock. Floating and auto-hidden
	/// panes and a group that is not laid out are left out.
	/// </summary>
	/// <returns>The groups, in no particular order.</returns>
	public IReadOnlyList<DockedPaneGroup> GetPaneGroups()
	{
		List<DockedPaneGroup> groups = [];

		foreach (LayoutAnchorablePane pane in Manager.Layout.Descendents().OfType<LayoutAnchorablePane>())
		{
			if (pane.FindParent<LayoutFloatingWindow>() is not null
				|| pane.SelectedContent is not LayoutAnchorable { IsHidden: false, ContentId: { } id, Content: FrameworkElement { IsVisible: true, ActualWidth: > 0.0 } content })
			{
				continue;
			}

			groups.Add(new DockedPaneGroup(id, content, content.TransformToAncestor(Manager).TransformBounds(new Rect(content.RenderSize))));
		}

		return groups;
	}

	/// <summary>
	/// Shows a panel when it is hidden and moves the keyboard focus into it: what every command that shows a pane does, so a person who works with the keyboard reaches the pane.
	/// </summary>
	/// <param name="id">The id of the panel.</param>
	public void ShowAndFocusPane(string id)
	{
		Presenter.ShowPanel(id);
		FocusPane(id);
	}

	/// <summary>
	/// Hides a visible panel, or shows a hidden one and moves the keyboard focus into it (the View menu entry of a pane and its key).
	/// </summary>
	/// <param name="id">The id of the panel.</param>
	public void TogglePane(string id)
	{
		if (Presenter.IsPanelVisible(id))
			Presenter.HidePanel(id);
		else
			ShowAndFocusPane(id);
	}

	/// <summary>
	/// Occurs when the arrangement changed: a tab or group moved, or a panel was docked, resized, hidden or floated.
	/// </summary>
	public event EventHandler? ArrangementChanged;

	/// <summary>
	/// Captures the arrangement: the editor groups, tabs and windows, and the text of the panels.
	/// </summary>
	/// <returns>The arrangement.</returns>
	public (EditorLayoutState Editors, string Panels) Capture()
		=> (Documents.Layout.Capture(), Presenter.CapturePanels());

	/// <summary>
	/// Applies a saved arrangement: the open tabs move into the saved groups and windows, and the panels stand where the text puts them (their titles are the string table's, whatever language the text was saved in).
	/// </summary>
	/// <param name="editors">The saved arrangement of the editors; one with no group leaves the tabs where they are.</param>
	/// <param name="panels">The saved text of the panels.</param>
	/// <exception cref="ArgumentException">The text of the panels cannot be read; the dock stays as it was.</exception>
	public void Apply(EditorLayoutState editors, string panels)
	{
		if (editors.Groups.Count > 0)
			Documents.Layout.Arrange(editors);

		Presenter.RestorePanels(panels);
		_autoHideSides.Remember();
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		Documents.Coordinator.AttachedDocumentChanged -= HandleDocumentChanged;
		_ = s_docks.Remove(Manager);
		Manager.LayoutChanged -= HandleArrangementChanged;
		Documents.Layout.Changed -= HandleArrangementChanged;

		_themeIcons.Dispose();
		_floatingWindows.Dispose();
		_rescue.Dispose();
		_flyouts.Dispose();
		_autoHideSides.Dispose();
		Presenter.Dispose();
	}

	private void HandleDocumentChanged(object? sender, EventArgs e)
		=> Presenter.Refresh();

	// The double click event of a control is direct, so it never reaches the manager, and a floating window is a window of its own: the second press is read on the header of the tab,
	// by a class handler that finds the dock of the manager that the tab belongs to (a header of another dock is not served here).
	private static void HandleHeaderPress(object sender, MouseButtonEventArgs e)
	{
		if (e.ClickCount == 2 && sender is LayoutDocumentTabItem { Model.Root.Manager: { } manager } header && s_docks.TryGetValue(manager, out StudioDock? dock))
			dock.KeepOnDoubleClick(header, e);
	}

	private void KeepOnDoubleClick(LayoutDocumentTabItem header, MouseButtonEventArgs e)
	{
		if ((e.OriginalSource ?? e.Source) is not DependencyObject source || IsOnButton(source, header))
			return;

		if (Presenter.TabOfHeader(header) is { IsOpen: true } tab)
			Documents.Layout.KeepOpen(tab);
	}

	// The close button and the pin of a header are buttons: a double click on one of them closes or unpins, and keeps nothing.
	private static bool IsOnButton(DependencyObject source, DependencyObject header)
	{
		for (DependencyObject? current = source; current is not null && !ReferenceEquals(current, header); current = ParentOf(current))
		{
			if (current is ButtonBase)
				return true;
		}

		return false;
	}

	private static DependencyObject? ParentOf(DependencyObject element)
		=> element is Visual or Visual3D ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);

	private void HandleArrangementChanged(object? sender, EventArgs e)
		=> ArrangementChanged?.Invoke(this, EventArgs.Empty);
}

/// <summary>
/// A group of docked panes that shows one pane: its id, its content and where the content is in the docking manager.
/// </summary>
/// <param name="Id">The id of the pane that is the selected tab of the group.</param>
/// <param name="Content">The content of the pane.</param>
/// <param name="Bounds">The area of the content, in the coordinates of the docking manager.</param>
internal readonly record struct DockedPaneGroup(string Id, FrameworkElement Content, Rect Bounds);
