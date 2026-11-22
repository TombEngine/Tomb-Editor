using AvalonDock.Controls;
using AvalonDock.Layout;
using System;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using TombIDE.ScriptingStudio.Controls;
using TombIDE.ScriptingStudio.Editors;
using TombIDE.ScriptingStudio.Shell;
using TombIDE.ScriptingStudio.UI;
using TombIDE.Shared;
using TombIDE.Shared.Docking;
using TombLib.Scripting.UI.Bases;
using TombLib.Scripting.UI.Editors;

namespace TombEditor.Tests.ScriptingStudio;

[TestClass]
public sealed class StudioAvalonDockHostViewTests
{
	[TestMethod]
	public void DocumentActivationToolPaneFocusAndLayoutRestorePreserveActiveContext()
	{
		StaTestHelper.RunInSta(() =>
		{
			using var firstFile = new TemporaryFile("first.txt");
			using var secondFile = new TemporaryFile("second.txt");
			var controller = new EditorDocumentController(new Version(1, 0), string.Empty);
			controller.RegisterDocument(new ScriptingDocumentRegistration(
				EditorType.Text,
				DocumentMode.PlainText,
				static _ => false,
				static _ => false,
				_ => new PlainTextEditor(),
				ScriptingDocumentContributions.None,
				isFallback: true));
			var pane = new TestDockPane();
			var host = new StudioAvalonDockHostView(controller, [pane]);

			try
			{
				host.RestoreDefaultLayout(new DockPanelState());
				controller.OpenFile(firstFile.Path);
				IEditorControl firstEditor = controller.CurrentEditor!;
				controller.OpenFile(secondFile.Path);
				IEditorControl secondEditor = controller.CurrentEditor!;

				Assert.AreSame(secondEditor, controller.CurrentDocumentContext.Editor);
				Assert.IsTrue(host.EnsurePane(pane));
				Assert.IsTrue(host.ShowPane(pane));
				Assert.AreSame(secondEditor, controller.CurrentDocumentContext.Editor);

				controller.ActivateEditor(firstEditor);
				Assert.AreSame(firstEditor, controller.CurrentDocumentContext.Editor);

				string layout = host.SaveLayout();
				Assert.IsFalse(string.IsNullOrWhiteSpace(layout));

				host.RestoreLayout(layout, new DockPanelState());
				Assert.AreSame(firstEditor, controller.CurrentDocumentContext.Editor);
			}
			finally
			{
				host.DetachDocumentController();
				pane.Dispose();
				foreach (IEditorControl editor in controller.GetOpenEditors().ToList())
					controller.TryCloseEditor(editor);
			}
		});
	}

	[TestMethod]
	public void FloatingWindows_GetKeyboardInterop_WhenFloatedAndWhenRestored()
	{
		StaTestHelper.RunInSta(() =>
		{
			var controller = new EditorDocumentController(new Version(1, 0), string.Empty);
			var pane = new TestDockPane();
			var host = new StudioAvalonDockHostView(controller, [pane]);
			var interopWindows = new List<Window>();
			host.EnableKeyboardInterop = interopWindows.Add;
			using var hostWindow = new HostWindow(host);

			try
			{
				host.RestoreDefaultLayout(new DockPanelState());
				host.EnsurePane(pane);
				PumpDispatcher();

				// Dragged out by the user.
				LayoutAnchorable anchorable = host.DockingManager.Layout.Descendents().OfType<LayoutAnchorable>().Single();
				anchorable.Float();
				PumpDispatcher();

				Assert.AreEqual(1, interopWindows.Count, "The floating window was not registered for keyboard interop.");
				Assert.IsTrue(host.DockingManager.FloatingWindows.Contains(interopWindows[0]));

				// Brought back by a restored layout: AvalonDock raises no creation event for it.
				string layout = host.SaveLayout();
				host.DockingManager.DockAllFloatingWindows();
				interopWindows.Clear();
				host.RestoreLayout(layout, new DockPanelState());
				PumpDispatcher();

				// A window is shown (and loaded) by AvalonDock; raise Loaded by hand where the test process cannot show windows.
				foreach (LayoutFloatingWindowControl floatingWindow in host.DockingManager.FloatingWindows.ToList())
				{
					if (!floatingWindow.IsLoaded)
						floatingWindow.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
				}

				Assert.AreEqual(1, interopWindows.Count, "The restored floating window was not registered for keyboard interop.");
				Assert.IsTrue(host.DockingManager.FloatingWindows.Contains(interopWindows[0]));
			}
			finally
			{
				host.DetachDocumentController();
				host.DockingManager.DockAllFloatingWindows();
				pane.Dispose();
			}
		});
	}

	[TestMethod]
	public void DefaultLayout_GivesSidePanesAndBottomPanesTheirRegionSizes()
	{
		StaTestHelper.RunInSta(() =>
		{
			var controller = new EditorDocumentController(new Version(1, 0), string.Empty);
			SizedTestPane[] panes = CreateClassicScriptPanes();
			var host = new StudioAvalonDockHostView(controller, panes);
			using var hostWindow = new HostWindow(host, width: 1500, height: 1000);

			try
			{
				host.RestoreDefaultLayout(DefaultLayouts.ClassicScriptLayout);
				PumpDispatcher();

				// DefaultLayouts sizes the side regions 250 wide and the bottom regions 200 / 220 high (the WinForms layout).
				Assert.AreEqual(250.0, GetPaneControl(host, "ContentExplorer").ActualWidth, 6.0, "Left pane width.");
				Assert.AreEqual(250.0, GetPaneControl(host, "FileExplorer").ActualWidth, 6.0, "Right pane width.");
				Assert.AreEqual(200.0, GetPaneControl(host, "ReferenceBrowser").ActualHeight, 30.0, "Bottom pane height.");
				Assert.IsTrue(GetPaneControl(host, "LuaDiagnostics").ActualWidth > 200.0, "The second bottom pane is readable.");
			}
			finally
			{
				host.DetachDocumentController();
			}
		});
	}

	[TestMethod]
	public void DefaultLayout_ListingAPaneInTwoGroups_ShowsItOnce()
	{
		StaTestHelper.RunInSta(() =>
		{
			var controller = new EditorDocumentController(new Version(1, 0), string.Empty);
			var host = new StudioAvalonDockHostView(controller, CreateClassicScriptPanes());
			using var hostWindow = new HostWindow(host);

			try
			{
				// ClassicScriptLayout lists SearchResults in both bottom groups.
				host.RestoreDefaultLayout(DefaultLayouts.ClassicScriptLayout);

				int count = host.DockingManager.Layout.Descendents().OfType<LayoutAnchorable>().Count(a => a.ContentId == "SearchResults");

				Assert.AreEqual(1, count);
			}
			finally
			{
				host.DetachDocumentController();
			}
		});
	}

	[TestMethod]
	public void Panes_GetFlyoutSizeFromTheirDefaultAndMinimumSize_AlsoAfterALayoutRestore()
	{
		StaTestHelper.RunInSta(() =>
		{
			var controller = new EditorDocumentController(new Version(1, 0), string.Empty);
			SizedTestPane[] panes = CreateClassicScriptPanes();
			var host = new StudioAvalonDockHostView(controller, panes);
			using var hostWindow = new HostWindow(host);

			try
			{
				host.RestoreDefaultLayout(DefaultLayouts.ClassicScriptLayout);
				AssertFlyoutSizes(host, panes);

				// A saved layout does not carry the flyout minimum; it is applied again.
				string layout = host.SaveLayout();
				host.RestoreLayout(layout, new DockPanelState());
				AssertFlyoutSizes(host, panes);

				foreach (LayoutAnchorablePane layoutPane in host.DockingManager.Layout.Descendents().OfType<LayoutAnchorablePane>())
					Assert.IsTrue(layoutPane.DockMinWidth >= 180.0, "Pane minimum width.");
			}
			finally
			{
				host.DetachDocumentController();
			}
		});
	}

	[TestMethod]
	public void PaneAddedLater_OpensAtItsDefaultWidth()
	{
		StaTestHelper.RunInSta(() =>
		{
			var controller = new EditorDocumentController(new Version(1, 0), string.Empty);
			var pane = new SizedTestPane("Late", StudioDockPaneLocation.Left, new System.Windows.Size(300, 320));
			var host = new StudioAvalonDockHostView(controller, [pane]);
			using var hostWindow = new HostWindow(host);

			try
			{
				host.RestoreDefaultLayout(new DockPanelState());
				Assert.IsTrue(host.EnsurePane(pane));

				var layoutPane = (LayoutAnchorablePane)host.DockingManager.Layout.Descendents().OfType<LayoutAnchorable>().Single().Parent;

				Assert.AreEqual(300.0, layoutPane.DockWidth.Value);
				Assert.IsTrue(layoutPane.DockWidth.IsAbsolute);
			}
			finally
			{
				host.DetachDocumentController();
			}
		});
	}

	private static void AssertFlyoutSizes(StudioAvalonDockHostView host, SizedTestPane[] panes)
	{
		foreach (SizedTestPane pane in panes)
		{
			LayoutAnchorable anchorable = host.DockingManager.Layout.Descendents().OfType<LayoutAnchorable>().Single(a => a.ContentId == pane.SerializationKey);

			Assert.AreEqual(pane.MinimumSize.Width, anchorable.AutoHideMinWidth, pane.SerializationKey);
			Assert.AreEqual(pane.MinimumSize.Height, anchorable.AutoHideMinHeight, pane.SerializationKey);
			Assert.AreEqual(pane.DefaultSize.Width, anchorable.AutoHideWidth, pane.SerializationKey);
			Assert.AreEqual(pane.DefaultSize.Height, anchorable.AutoHideHeight, pane.SerializationKey);
		}
	}

	private static LayoutAnchorablePaneControl GetPaneControl(StudioAvalonDockHostView host, string contentId)
		=> FindVisualChildren<LayoutAnchorablePaneControl>(host.DockingManager)
			.First(control => control.Model is LayoutAnchorablePane pane && pane.Children.OfType<LayoutAnchorable>().Any(a => a.ContentId == contentId));

	private static IEnumerable<T> FindVisualChildren<T>(DependencyObject root)
		where T : DependencyObject
	{
		int count = VisualTreeHelper.GetChildrenCount(root);

		for (int i = 0; i < count; i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);

			if (child is T match)
				yield return match;

			foreach (T nested in FindVisualChildren<T>(child))
				yield return nested;
		}
	}

	private static SizedTestPane[] CreateClassicScriptPanes() =>
	[
		new("ContentExplorer", StudioDockPaneLocation.Right, new System.Windows.Size(260, 320)),
		new("FileExplorer", StudioDockPaneLocation.Left, new System.Windows.Size(280, 320)),
		new("ReferenceBrowser", StudioDockPaneLocation.Bottom, new System.Windows.Size(520, 240)),
		new("CompilerLogs", StudioDockPaneLocation.Bottom, new System.Windows.Size(420, 220)),
		new("SearchResults", StudioDockPaneLocation.Bottom, new System.Windows.Size(420, 220)),
		new("LuaDiagnostics", StudioDockPaneLocation.Bottom, new System.Windows.Size(420, 220)),
		new("LuaReferencesResults", StudioDockPaneLocation.Bottom, new System.Windows.Size(420, 220))
	];

	private static void PumpDispatcher()
	{
		// Other tests create a WPF Application on their own test thread. Once that thread has ended, the process
		// cannot run a dispatcher frame any more (PushFrame never returns). Run this class alone to cover these tests.
		Application? application = Application.Current;

		if (application is not null && !application.Dispatcher.Thread.IsAlive)
			Assert.Inconclusive("A WPF Application of an earlier test is shutting down; a dispatcher frame cannot run in this process.");

		var frame = new DispatcherFrame();
		var timeout = new DispatcherTimer(TimeSpan.FromSeconds(3), DispatcherPriority.Normal, (_, _) => frame.Continue = false, Dispatcher.CurrentDispatcher);
		Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
		Dispatcher.PushFrame(frame);
		timeout.Stop();
	}

	// Hosts the control in a plain HwndSource instead of a Window. Other tests create a WPF Application on their own
	// test thread; when that thread ends, the Application is marked as shutting down for the whole process and
	// Window.Show does nothing (or hangs) from then on. An HwndSource does not depend on the Application.
	private sealed class HostWindow : IDisposable
	{
		private readonly HwndSource _source;

		public HostWindow(UIElement content, double width = 900, double height = 600)
		{
			_source = new HwndSource(new HwndSourceParameters("StudioDockHostTest", (int)width, (int)height) { WindowStyle = 0 })
			{
				RootVisual = (Visual)content
			};
		}

		public void Dispose()
			=> _source.Dispose();
	}

	private sealed class SizedTestPane(string key, StudioDockPaneLocation location, System.Windows.Size size)
		: StudioDockPane(key, key, location, size)
	{
		public override UIElement Content { get; } = new FrameworkElement();
	}

	private sealed class TestDockPane : StudioDockPane
	{
		public TestDockPane()
			: base("Test", "TestPane", StudioDockPaneLocation.Bottom, new System.Windows.Size(200, 100))
		{ }

		public override UIElement Content { get; } = new FrameworkElement();
	}

	private sealed class TemporaryFile : IDisposable
	{
		public TemporaryFile(string fileName)
		{
			Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"TombEditor-{Guid.NewGuid():N}-{fileName}");
			File.WriteAllText(Path, string.Empty);
		}

		public string Path { get; }

		public void Dispose()
		{
			if (File.Exists(Path))
				File.Delete(Path);
		}
	}
}