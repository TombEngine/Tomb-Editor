using AvalonDock;
using DarkUI.WPF;
using DarkUI.WPF.AvalonDock;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents.Views.Docking.AvalonDock.Wpf;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Windows;
using System.Windows.Forms.Integration;
using TombIDE.ScriptingStudio.Documents;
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
/// twice. The ghost window cleanup and the return of the focus to the editor are library duties; <c>FocusTargetOf</c> names the text area.
/// </para>
/// </remarks>
internal sealed class StudioDock : IDisposable
{
	private readonly IDisposable _floatingWindows;
	private readonly IDisposable _rescue;

	/// <summary>
	/// Initializes a new instance of the <see cref="StudioDock"/> class.
	/// </summary>
	/// <param name="documents">The documents whose layout the dock shows.</param>
	/// <param name="router">The key router that serves the floating windows.</param>
	/// <param name="dispatcher">The UI dispatcher.</param>
	/// <param name="logger">The logger the presenter reports its faults to.</param>
	/// <param name="enableKeyboardInterop">
	/// Gives a floating window the keyboard of the WinForms host; <see langword="null"/> uses <see cref="ElementHost.EnableModelessKeyboardInterop"/>.
	/// </param>
	public StudioDock(
		DocumentSession documents,
		WorkbenchKeyRouter router,
		IUiDispatcher dispatcher,
		ILogger<StudioDock> logger,
		Action<Window>? enableKeyboardInterop = null)
	{
		Documents = documents;

		var hooks = new EditorAvalonDockPresenterHooks
		{
			TitleOf = DocumentSession.TitleOf,
			ContentOf = DocumentSession.ContentOf,
			IsModifiedOf = tab => documents.IsModified(tab.DocumentUri),
			FocusTargetOf = static tab => DocumentSession.ViewOf(tab)?.Editor.TextArea
		};

		Presenter = new EditorAvalonDockPresenter(documents.Layout, documents.Closer, dispatcher, hooks, logger);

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
		_rescue = FloatingWindowRescuer.Attach(Manager);

		// The header shows the unsaved marker of a tab, so a change of the document refreshes the tabs.
		documents.Coordinator.AttachedDocumentChanged += HandleDocumentChanged;
	}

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

	/// <inheritdoc/>
	public void Dispose()
	{
		Documents.Coordinator.AttachedDocumentChanged -= HandleDocumentChanged;

		_floatingWindows.Dispose();
		_rescue.Dispose();
		Presenter.Dispose();
	}

	private void HandleDocumentChanged(object? sender, EventArgs e)
		=> Presenter.Refresh();
}
