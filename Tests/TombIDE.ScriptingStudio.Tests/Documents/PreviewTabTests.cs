using AvalonDock.Controls;
using AvalonDock.Layout;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// What keeps a preview tab (owner feedback N9, N10): a double click on its header and the first edit of its text, as in VS Code, and the Keep Open entry of the tab menu, which a kept tab
/// does not show at all.
/// </summary>
[TestClass]
public class PreviewTabTests
{
	private static async Task<EditorTab> OpenPreviewAsync(StudioHarness studio, string name)
	{
		EditorTab tab = await OpenAsync(studio, Path.Combine(studio.Root, name));

		Assert.IsTrue(tab.IsPreview);

		return tab;
	}

	private static async Task<EditorTab> OpenAsync(StudioHarness studio, string path)
		=> await studio.Services.GetRequiredService<DocumentSession>().OpenAsync(path, preview: true) ?? throw new InvalidOperationException("The file did not open: " + path);

	private static ScriptEditorView ViewOf(EditorTab tab)
		=> DocumentSession.GetView(tab) ?? throw new InvalidOperationException("The tab has no editor.");

	[TestMethod]
	public void EditingAPreviewCodeTab_KeepsIt_AndTheNextPreviewDoesNotReplaceIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = await OpenPreviewAsync(studio, "Notes.txt");

		ViewOf(tab).Editor.Document.Insert(0, "typed ");

		await WpfTestHost.WaitUntilAsync(() => !tab.IsPreview, "the first edit keeps the preview tab");

		// A preview that comes next opens beside the kept tab and does not close it with its text.
		string other = Path.Combine(studio.Root, "Other.txt");

		await File.WriteAllTextAsync(other, "other\r\n");

		EditorTab next = await OpenAsync(studio, other);

		Assert.IsTrue(tab.IsOpen);
		Assert.IsTrue(next.IsPreview);
	});

	[TestMethod]
	public void APreviewTabThatIsOnlyLookedAt_StaysAPreview_AndTheNextPreviewReplacesIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		EditorTab tab = await OpenPreviewAsync(studio, "Notes.txt");
		string other = Path.Combine(studio.Root, "Other.txt");

		await File.WriteAllTextAsync(other, "other\r\n");

		EditorTab next = await OpenAsync(studio, other);

		Assert.IsFalse(tab.IsOpen, "The next preview replaced the one that was only looked at.");
		Assert.IsTrue(next.IsPreview);
	});

	[TestMethod]
	public void ADoubleClickOnTheHeaderOfAPreviewTab_KeepsIt_AndOnTheHeaderOfAKeptTabChangesNothing() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab preview = await OpenPreviewAsync(studio, "Notes.txt");
		EditorTab kept = documents.Layout.Groups.SelectMany(static group => group.Tabs).First(tab => !tab.IsPreview);

		WpfTestHost.Flush();
		studio.View.UpdateLayout();

		// A double click on the header of a tab that is kept already, which is another tab.
		DoubleClick(HeaderOf(studio, kept));

		Assert.IsTrue(preview.IsPreview, "The double click on another tab does not touch this one.");

		LayoutDocumentTabItem header = HeaderOf(studio, preview);

		Assert.AreSame(preview, studio.View.Dock.Presenter.TabOfHeader(header), "The header belongs to the tab.");

		DoubleClick(header);

		Assert.IsFalse(preview.IsPreview, "The double click on the header keeps the tab.");
		Assert.IsTrue(preview.IsOpen);

		DoubleClick(HeaderOf(studio, preview));

		Assert.IsFalse(preview.IsPreview);
	});

	[TestMethod]
	public void ADoubleClickOnTheCloseButtonOrThePinOfAHeader_KeepsNothing() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		EditorTab preview = await OpenPreviewAsync(studio, "Notes.txt");

		WpfTestHost.Flush();
		studio.View.UpdateLayout();

		LayoutDocumentTabItem header = HeaderOf(studio, preview);
		ButtonBase[] buttons = [.. Descendants<ButtonBase>(header)];

		Assert.IsTrue(buttons.Length > 0, "The header has a button to close the tab.");

		foreach (ButtonBase button in buttons)
			DoubleClick(button);

		Assert.IsTrue(preview.IsPreview, "A double click on a button of the header closes or unpins, and keeps nothing.");

		// The same header, away from its button, keeps the tab.
		DoubleClick(header);

		Assert.IsFalse(preview.IsPreview);
	});

	[TestMethod]
	public void ADoubleClickOnAHeaderThatIsOutsideTheManager_LikeOneOfAFloatingWindow_KeepsTheTab() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		EditorTab preview = await OpenPreviewAsync(studio, "Notes.txt");

		WpfTestHost.Flush();
		studio.View.UpdateLayout();

		// A header of a floating window stands in a window of its own, so it has no path to the manager in the visual tree; the tab is found by the model of the header.
		var floating = new LayoutDocumentTabItem { Model = HeaderOf(studio, preview).Model };
		var window = new Window { Content = floating, Width = 200, Height = 60, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		window.Show();

		try
		{
			DoubleClick(floating);

			Assert.IsFalse(preview.IsPreview);
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	[TestMethod]
	public void KeepOpen_IsHiddenOnAKeptTab_AndShownOnAPreviewTab() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var commands = studio.Provider.GetRequiredService<CommandHost>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var surfaces = studio.Services.GetRequiredService<StudioSurfaceHost>();
		EditorTab preview = await OpenPreviewAsync(studio, "Notes.txt");
		CommandDescriptor keepOpen = commands.Catalog.Descriptors.Single(static descriptor => descriptor.Id == StudioCommandIds.TabKeepOpen);

		Assert.IsTrue(keepOpen.IsSupported());
		CollectionAssert.Contains(OpenedTabMenu(surfaces), "Keep Open");

		documents.Layout.KeepOpen(preview);
		commands.RaiseCommandStateChanged();

		Assert.IsFalse(keepOpen.IsSupported(), "A kept tab has nothing to keep.");
		Assert.IsFalse(commands.CanRun(StudioCommandIds.TabKeepOpen));
		CollectionAssert.DoesNotContain(OpenedTabMenu(surfaces), "Keep Open");
		CollectionAssert.Contains(OpenedTabMenu(surfaces), "Pin Tab", "The other entries of the menu are still there.");
	});

	private static LayoutDocumentTabItem HeaderOf(StudioHarness studio, EditorTab tab)
	{
		string title = DocumentSession.GetTitle(tab);

		return Descendants<LayoutDocumentTabItem>(studio.View.Dock.Manager).FirstOrDefault(item => item.Model is LayoutDocument document && document.Title == title)
			?? throw new InvalidOperationException("The tab " + title + " has no header on the dock.");
	}

	// A double click: the first press, then the second, which the input system gives a click count of 2.
	private static void DoubleClick(UIElement header)
	{
		SurfaceMouse.PressOn(header);
		SurfaceMouse.PressOn(header, clickCount: 2);
	}

	private static IEnumerable<T> Descendants<T>(DependencyObject root)
		where T : DependencyObject
	{
		int count = VisualTreeHelper.GetChildrenCount(root);

		for (int i = 0; i < count; i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);

			if (child is T match)
				yield return match;

			foreach (T inner in Descendants<T>(child))
				yield return inner;
		}
	}

	private static string[] OpenedTabMenu(StudioSurfaceHost surfaces)
	{
		ContextMenu menu = surfaces.CreateContextMenu(static () => TabCommands.ContextMenu) ?? throw new InvalidOperationException("The window has no surface yet.");
		var anchor = new Border { Width = 10, Height = 10 };
		var window = new Window { Content = anchor, Width = 100, Height = 100, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		window.Show();

		try
		{
			anchor.ContextMenu = menu;
			menu.PlacementTarget = anchor;
			menu.IsOpen = true;
			WpfTestHost.Flush();

			string[] headers = [.. menu.Items.OfType<MenuItem>().Where(static item => item.Visibility == Visibility.Visible).Select(static item => MenuHeader.Of(item.Header))];

			menu.IsOpen = false;

			return headers;
		}
		finally
		{
			window.Close();
		}
	}
}
