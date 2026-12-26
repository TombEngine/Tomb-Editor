using AvalonDock.Layout;
using DarkUI.WPF.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.QuickPick;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TestSupport;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Palette;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Icons;
using TombLib.Scripting.Catalogs;
using TombLib.Scripting.IrisScript.Types;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Settings;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The Script Catalog view: the current column and the copies, the Description toggle, the reference descriptions in the reference split, the table
/// tab, the F12 lookup and the column hiding of a narrow pane.
/// </summary>
[TestClass]
public class ScriptCatalogViewTests
{
	private const char BreakOpportunity = '\u200B';

	private sealed class FakeClipboard : IStudioClipboard
	{
		public List<string> Texts { get; } = [];

		public void SetText(string text)
			=> Texts.Add(text);
	}

	private sealed class TextBlockRenderer : IReferenceDescriptionRenderer
	{
		public UIElement Render(string text)
			=> new TextBlock { Text = text };
	}

	private static Task<StudioHarness> StartAsync(FakeClipboard clipboard, string? script = null)
		=> StudioHarness.StartAsync(
			seed: studio =>
			{
				_ = Directory.CreateDirectory(Path.Combine(studio.Root, "Engine"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), script ?? "[Language]\r\nFile= 0,English.txt\r\n");
			},
			configure: services =>
			{
				services.AddSingleton(TestProfiles.CatalogOf(TestProfiles.IrisScriptAndLua));
				services.AddSingleton<IStudioClipboard>(clipboard);
				services.AddSingleton<IReferenceDescriptionRenderer>(new TextBlockRenderer());
			});

	private static async Task<ScriptCatalogViewModel> LoadAsync(StudioHarness studio)
	{
		var catalog = studio.Services.GetRequiredService<ScriptCatalogViewModel>();

		await catalog.LoadAsync();

		return catalog;
	}

	private static CatalogCategory WithLongText(ScriptCatalogViewModel catalog)
		=> catalog.Categories.First(static category => category.Catalog.Columns.Any(static column => column.Kind == ScriptCatalogColumnKind.LongText));

	private static CatalogCategory WithDescriptions(ScriptCatalogViewModel catalog)
		=> catalog.Categories.First(static category => category.Catalog.HasDescriptions && category.Rows.Any(static row => !string.IsNullOrWhiteSpace(row.Row.Description)));

	private static CatalogRowItem RowWithUnderscore(CatalogCategory category)
		=> category.Rows.First(static row => row.Identity.Contains('_', StringComparison.Ordinal));

	[TestMethod]
	public void CtrlC_CopiesTheRawValueOfTheCurrentColumn_AndTheFooterNamesTheColumn() => WpfTestHost.RunAsync(async () =>
	{
		var clipboard = new FakeClipboard();

		await using StudioHarness studio = await StartAsync(clipboard);

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		CatalogCategory category = WithLongText(catalog);

		catalog.SelectedCategory = category;
		catalog.SelectedRow = category.Rows[category.Rows.Count / 2];

		// A row picked with the keyboard copies the column that the catalog calls its copy column.
		Assert.AreEqual(category.DefaultCopyIndex, catalog.CurrentColumnIndex);
		StringAssert.Contains(catalog.HintText, catalog.CurrentColumnHeader);

		for (int i = 0; i < category.Catalog.Columns.Count; i++)
		{
			catalog.SetCurrentColumn(i);
			catalog.CopyCell();

			Assert.AreEqual(catalog.SelectedRow.Values[i], clipboard.Texts[^1], "Column " + category.Catalog.Columns[i].Header);
			StringAssert.Contains(catalog.HintText, category.Catalog.Columns[i].Header);
		}

		Assert.AreEqual(category.Catalog.Columns.Count, clipboard.Texts.Count);
	});

	[TestMethod]
	public void AMacro_ShowsBreakOpportunities_ButCopiesItsRawValue() => WpfTestHost.RunAsync(async () =>
	{
		var clipboard = new FakeClipboard();

		await using StudioHarness studio = await StartAsync(clipboard);

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		CatalogCategory category = catalog.Categories.First(static category => category.Rows.Any(static row => row.Identity.Contains('_', StringComparison.Ordinal)));
		CatalogRowItem row = RowWithUnderscore(category);

		Assert.IsTrue(row.DisplayIdentity.Contains(BreakOpportunity, StringComparison.Ordinal), "The cell can wrap after an underscore.");
		Assert.AreEqual(row.Identity, row.DisplayIdentity.Replace(BreakOpportunity.ToString(), string.Empty, StringComparison.Ordinal));

		catalog.SelectedCategory = category;
		catalog.SelectedRow = row;
		catalog.CopyColumn(category.IdentityIndex);

		Assert.AreEqual(row.Identity, clipboard.Texts[^1]);
		Assert.IsFalse(clipboard.Texts[^1].Contains(BreakOpportunity, StringComparison.Ordinal));
	});

	[TestMethod]
	public void CopyRow_IsTabSeparated_WithEveryRawValue() => WpfTestHost.RunAsync(async () =>
	{
		var clipboard = new FakeClipboard();

		await using StudioHarness studio = await StartAsync(clipboard);

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		CatalogCategory category = WithLongText(catalog);

		catalog.SelectedCategory = category;
		catalog.SelectedRow = category.Rows[0];
		catalog.CopyRow();

		Assert.AreEqual(string.Join('\t', category.Rows[0].Values), clipboard.Texts[^1]);
		Assert.AreEqual(category.Catalog.Columns.Count, clipboard.Texts[^1].Split('\t').Length);
	});

	[TestMethod]
	public void NothingIsCopied_WhileNoRowIsSelected() => WpfTestHost.RunAsync(async () =>
	{
		var clipboard = new FakeClipboard();

		await using StudioHarness studio = await StartAsync(clipboard);

		ScriptCatalogViewModel catalog = await LoadAsync(studio);

		catalog.CopyCell();
		catalog.CopyRow();

		Assert.AreEqual(0, clipboard.Texts.Count);
	});

	[TestMethod]
	public void TheRowMenu_HasACopyItemForEveryColumnIncludingTheLongFields_ThenCopyRowAndOpenDescription() => WpfTestHost.RunAsync(async () =>
	{
		var clipboard = new FakeClipboard();

		await using StudioHarness studio = await StartAsync(clipboard);

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var view = new ScriptCatalogView(catalog);
		CatalogCategory category = WithLongText(catalog);

		catalog.SelectedCategory = category;

		Assert.IsNull(view.CreateRowMenu(), "No row, no menu.");

		catalog.SelectedRow = category.Rows[1];

		ContextMenu menu = view.CreateRowMenu()!;
		MenuItem[] items = [.. menu.Items.OfType<MenuItem>()];

		Assert.AreEqual(category.Catalog.Columns.Count + 2, items.Length);

		// The copies show the Copy icon of the Edit menu, and Open Description the icon of the description toggle.
		Assert.IsTrue(items[..^1].All(static item => item.Icon is Image { Source: { } source } && ReferenceEquals(source, IconSources.Load(IconId.Parse(CatalogMenuIcons.Copy)))), "The copy items show the Copy icon.");
		Assert.IsTrue(items[^1].Icon is Image { Source: { } description } && ReferenceEquals(description, IconSources.Load(IconId.Parse(CatalogMenuIcons.Description))), "Open Description shows the description icon.");

		for (int i = 0; i < category.Catalog.Columns.Count; i++)
		{
			StringAssert.Contains((string)items[i].Header, category.Catalog.Columns[i].Header);

			items[i].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

			Assert.AreEqual(category.Rows[1].Values[i], clipboard.Texts[^1]);
		}

		items[^2].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

		Assert.AreEqual(string.Join('\t', category.Rows[1].Values), clipboard.Texts[^1]);

		bool described = false;

		catalog.DescriptionRequested += (_, _) => described = true;
		items[^1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

		Assert.IsTrue(described);
	});

	[TestMethod]
	public void TheGridKeys_RunTheCopyCommands() => WpfTestHost.RunAsync(async () =>
	{
		var clipboard = new FakeClipboard();

		await using StudioHarness studio = await StartAsync(clipboard);

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var view = new ScriptCatalogView(catalog);
		var window = new Window { Content = view, Width = 900, Height = 500 };

		window.Show();

		try
		{
			catalog.SelectedRow = catalog.Rows[0];

			KeyBinding Find(Key key, ModifierKeys modifiers)
				=> view.RowGrid.InputBindings.OfType<KeyBinding>().Single(binding => binding.Key == key && binding.Modifiers == modifiers);

			Find(Key.C, ModifierKeys.Control).Command.Execute(null);

			Assert.AreEqual(catalog.Rows[0].Values[catalog.CurrentColumnIndex], clipboard.Texts[^1]);

			Find(Key.C, ModifierKeys.Control | ModifierKeys.Shift).Command.Execute(null);

			Assert.AreEqual(string.Join('\t', catalog.Rows[0].Values), clipboard.Texts[^1]);

			bool described = false;

			catalog.DescriptionRequested += (_, _) => described = true;
			Find(Key.Return, ModifierKeys.None).Command.Execute(null);

			Assert.IsTrue(described, "Enter opens the description.");
			Assert.AreEqual(ClipboardCopyMode(view), DataGridClipboardCopyMode.None, "The grid does not copy with its own command.");
		}
		finally
		{
			window.Close();
		}
	});

	private static DataGridClipboardCopyMode ClipboardCopyMode(ScriptCatalogView view)
		=> view.RowGrid.ClipboardCopyMode;

	[TestMethod]
	public void TheDescriptionToggle_FollowsTheSelection_WhileItIsOn() => WpfTestHost.RunAsync(async () =>
	{
		var clipboard = new FakeClipboard();

		await using StudioHarness studio = await StartAsync(clipboard);

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		CatalogCategory described = WithDescriptions(catalog);
		var requested = new List<string>();

		catalog.DescriptionRequested += (_, e) => requested.Add(e.Row.Identity);
		catalog.SelectedCategory = described;

		Assert.IsTrue(catalog.CanShowDescription);

		catalog.SelectedRow = described.Rows[0];

		Assert.AreEqual(0, requested.Count, "A selection alone opens nothing.");

		catalog.IsDescriptionOpen = true;

		CollectionAssert.AreEqual(new[] { described.Rows[0].Identity }, requested, "Turning the toggle on shows the selected row.");

		catalog.SelectedRow = described.Rows[1];

		CollectionAssert.AreEqual(new[] { described.Rows[0].Identity, described.Rows[1].Identity }, requested, "The split follows the selection.");

		catalog.IsDescriptionOpen = false;
		catalog.SelectedRow = described.Rows[2];

		Assert.AreEqual(2, requested.Count, "Off again, nothing follows.");
	});

	[TestMethod]
	public void ADescription_OpensInTheReferenceSplit_WithTheLongFieldsFirst_AndALaterOneReusesTheTab() => WpfTestHost.RunAsync(async () =>
	{
		var clipboard = new FakeClipboard();

		await using StudioHarness studio = await StartAsync(clipboard);

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var group = studio.Services.GetRequiredService<ReferenceGroupService>();
		CatalogCategory category = WithLongText(catalog);

		Assert.IsNull(group.ReferenceGroup);

		catalog.SelectedCategory = category;
		catalog.SelectedRow = category.Rows[0];
		catalog.OpenDescription();

		Assert.IsNotNull(group.ReferenceGroup, "The first description opens the reference group.");
		Assert.AreEqual(1, group.ReferenceGroup.Tabs.Count);

		var content = (ReferenceTabContent)group.ReferenceGroup.Tabs[0].Tag!;
		string text = ((TextBlock)content.View).Text;
		int longColumn = category.Catalog.Columns.ToList().FindIndex(static column => column.Kind == ScriptCatalogColumnKind.LongText);

		StringAssert.StartsWith(text, category.Catalog.Columns[longColumn].Header + ": ", "The long field is a labelled line.");
		Assert.AreEqual(category.Rows[0].Identity, content.Title);

		catalog.SelectedRow = category.Rows[1];
		catalog.OpenDescription();

		Assert.AreEqual(1, group.ReferenceGroup.Tabs.Count, "The preview tab is reused.");
		Assert.AreEqual(category.Rows[1].Identity, ((ReferenceTabContent)group.ReferenceGroup.Tabs[0].Tag!).Title);
	});

	[TestMethod]
	public void AnEntryWithNoDescription_ShowsTheWinFormsTextInline_NotAMessageBoxOrAnEmptyTab() => WpfTestHost.RunAsync(async () =>
	{
		var clipboard = new FakeClipboard();

		await using StudioHarness studio = await StartAsync(clipboard);

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var group = studio.Services.GetRequiredService<ReferenceGroupService>();
		CatalogCategory category = catalog.Categories.First(static category => !category.Catalog.HasDescriptions && category.Catalog.Columns.All(static column => column.Kind != ScriptCatalogColumnKind.LongText));
		CatalogRowItem row = category.Rows.First(static row => !string.IsNullOrWhiteSpace(row.Identity));

		catalog.SelectedCategory = category;
		catalog.SelectedRow = row;
		catalog.OpenDescription();

		var content = (ReferenceTabContent)group.ReferenceGroup!.Tabs[0].Tag!;

		Assert.AreEqual($"No description found for the {row.Identity.ToUpperInvariant()} flag.", ((TextBlock)content.View).Text);
	});

	[TestMethod]
	public void AVariablePlaceholder_ShowsItsCodeInTheDefinition_NotTheMissingDescriptionText() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var group = studio.Services.GetRequiredService<ReferenceGroupService>();
		CatalogCategory category = catalog.Categories.Single(static category => category.Catalog.Id == "variablePlaceholders");

		catalog.SelectedCategory = category;
		catalog.SelectedRow = category.Rows[0];
		catalog.OpenDescription();

		var content = group.ReferenceGroup?.Tabs[0].Tag as ReferenceTabContent ?? throw new InvalidOperationException("The definition did not open.");
		string body = ((TextBlock)content.View).Text;

		Assert.AreEqual("Variable placeholder Text1. Its code is #0020: a script writes the code where it uses the placeholder.", body);
		Assert.IsFalse(body.Contains("No description found", StringComparison.Ordinal));
	});

	[TestMethod]
	public void TheSearch_FindsAPlaceholderByItsTextAndCode_ButNotByTheWordsOfItsDerivedDescription() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		CatalogCategory category = catalog.Categories.Single(static category => category.Catalog.Id == "variablePlaceholders");

		catalog.SelectedCategory = category;

		// The words of the description ("code", "script", "placeholder") are in every row, so they match none.
		foreach (string word in new[] { "code", "script", "placeholder" })
		{
			catalog.SearchText = word;
			catalog.ApplySearch();

			Assert.AreEqual(0, catalog.Rows.Count, $"The word '{word}' of the derived description is not searchable.");
		}

		// The two values stay searchable.
		catalog.SearchText = "text1";
		catalog.ApplySearch();

		Assert.IsTrue(catalog.Rows.Any(static row => row.Identity == "Text1"));

		catalog.SearchText = "#0020";
		catalog.ApplySearch();

		Assert.IsTrue(catalog.Rows.Any(static row => row.Identity == "Text1"));
	});

	private static async Task IdleAsync(StudioHarness studio)
	{
		var done = new TaskCompletionSource();

		studio.Services.GetRequiredService<IUiDispatcher>().Post(() => done.SetResult(), UiDispatcherPriority.ContextIdle);

		await done.Task;
	}

	[TestMethod]
	public void OpenAsTable_ShowsTheWholeCategoryWithItsLongTexts_AndCopiesLikeThePane() => WpfTestHost.RunAsync(async () =>
	{
		var clipboard = new FakeClipboard();

		await using StudioHarness studio = await StartAsync(clipboard);

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var group = studio.Services.GetRequiredService<ReferenceGroupService>();
		CatalogCategory category = WithLongText(catalog);

		catalog.SelectedCategory = category;

		DocumentSession documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab code = documents.Layout.ActiveTab!;
		var activations = new List<EditorTab?>();

		documents.Layout.Changed += (_, _) => activations.Add(documents.Layout.ActiveTab);

		catalog.OpenAsTable();

		// The dock builds the pane after the layout changed and takes the activation for it; the studio gives it back to the code once the dock has settled. Everything
		// that is idle has run after two rounds of the lowest priority, whatever the load, so no assertion looks at the moment before the dock acted.
		await IdleAsync(studio);
		await IdleAsync(studio);

		Assert.IsTrue(activations.Any(tab => tab is not null && !ReferenceEquals(tab, code)), "The reference tab was active at some point: the correction below was needed, not skipped because nothing happened.");

		Assert.AreSame(code, documents.Layout.ActiveTab, "The table opens beside the code and the focus stays in the code: " + (documents.Layout.ActiveTab is { } t ? DocumentSession.GetTitle(t) : "none") + " vs " + DocumentSession.GetTitle(code));
		Assert.IsNotNull(documents.ActiveView, "The status bar and the Edit menu still have an editor.");

		var content = (ReferenceTabContent)group.ReferenceGroup!.Tabs[0].Tag!;
		var table = (CatalogTableView)content.View;

		Assert.AreEqual(category.Catalog.Title, content.Title);
		Assert.AreEqual(category.Catalog.Columns.Count, table.Grid.Columns.Count, "The table has every column, the long texts too.");
		Assert.AreEqual(category.Rows.Count, table.Grid.Items.Count);
		Assert.IsTrue(table.Grid.IsReadOnly);

		// The copy is the one of the pane: the raw value of the current cell, the row tab separated.
		table.Grid.SelectedItem = category.Rows[2];
		// The name leads and the number follows it, so the column of the second catalog column is found by its header.
		table.Grid.CurrentCell = new DataGridCellInfo(category.Rows[2], table.Grid.Columns.Single(column => column.Header?.ToString() == category.Catalog.Columns[1].Header));
		table.CopyCell();

		Assert.AreEqual(category.Rows[2].Values[1], clipboard.Texts[^1]);

		table.CopyRow();

		Assert.AreEqual(string.Join('\t', category.Rows[2].Values), clipboard.Texts[^1]);

		// A second request shows the same tab again.
		catalog.OpenAsTable();

		Assert.AreEqual(1, group.ReferenceGroup.Tabs.Count);
	});

	private static IEnumerable<T> Descendants<T>(DependencyObject root)
		where T : DependencyObject
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);

			if (child is T match)
				yield return match;

			foreach (T descendant in Descendants<T>(child))
				yield return descendant;
		}
	}

	private static EditorGroup ReferenceGroupOf(ReferenceGroupService references)
		=> references.ReferenceGroup ?? throw new InvalidOperationException("No reference group is open.");

	private static EditorTab ShownIn(EditorGroup group)
		=> group.ActiveTab ?? throw new InvalidOperationException("The group shows no tab.");

	private static CatalogTableView ViewOf(EditorTab tab)
		=> tab.Tag is ReferenceTabContent { View: CatalogTableView view } ? view : throw new InvalidOperationException("The tab is no table.");

	private static async Task SettleAsync(StudioHarness studio)
	{
		await IdleAsync(studio);
		await IdleAsync(studio);
	}

	[TestMethod]
	public void ADefinitionOpensBesideTheTableAndNeverReplacesIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var references = studio.Services.GetRequiredService<ReferenceGroupService>();
		CatalogCategory category = WithDescriptions(catalog);

		catalog.SelectedCategory = category;
		catalog.OpenAsTable();
		await IdleAsync(studio);

		EditorTab table = ReferenceGroupOf(references).Tabs.Single();

		Assert.IsFalse(table.IsPreview, "A table is a kept tab: a definition does not replace it.");

		// A double click on an item of the pane shows its definition, selected, beside the table.
		catalog.SelectedRow = category.Rows[0];
		catalog.OpenDescription();
		await SettleAsync(studio);

		EditorTab first = ShownIn(ReferenceGroupOf(references));

		Assert.AreNotSame(table, first, "The definition is the tab that the group shows.");
		Assert.AreEqual(category.Rows[0].Identity, DocumentSession.GetTitle(first));
		Assert.IsTrue(first.IsPreview);
		Assert.IsTrue(table.IsOpen, "The table is still there.");
		Assert.IsTrue(IsSelectedInDock(studio, first), "The dock shows the definition.");

		// The next definition replaces the first one, not the table.
		catalog.SelectedRow = category.Rows[1];
		catalog.OpenDescription();
		await SettleAsync(studio);

		EditorTab second = ShownIn(ReferenceGroupOf(references));

		Assert.IsFalse(first.IsOpen);
		Assert.IsTrue(table.IsOpen);
		Assert.AreEqual(category.Rows[1].Identity, DocumentSession.GetTitle(second));
		Assert.AreEqual(2, ReferenceGroupOf(references).Tabs.Count);

		// The table of the category is reachable again: opening it selects the tab that is there.
		catalog.OpenAsTable();
		await SettleAsync(studio);

		Assert.AreEqual(2, ReferenceGroupOf(references).Tabs.Count);
		Assert.AreSame(table, ShownIn(ReferenceGroupOf(references)), "The existing table tab is shown, not a new one.");
		Assert.IsTrue(second.IsOpen, "The definition stays as the preview tab.");
		Assert.IsTrue(IsSelectedInDock(studio, table));
	});

	[TestMethod]
	public void OpeningTheTableAgain_ShowsTheViewThatIsThere_AndBuildsNoNewTable() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var references = studio.Services.GetRequiredService<ReferenceGroupService>();
		CatalogCategory category = WithLongText(catalog);

		catalog.SelectedCategory = category;
		catalog.OpenAsTable();
		await SettleAsync(studio);

		EditorTab table = ReferenceGroupOf(references).Tabs.Single();
		CatalogTableView view = ViewOf(table);

		catalog.OpenAsTable();
		await SettleAsync(studio);

		EditorTab again = ReferenceGroupOf(references).Tabs.Single();

		Assert.AreSame(table, again);
		Assert.AreSame(view, ViewOf(again), "The table that is open is shown again, not built again.");
	});

	[TestMethod]
	public void ATableOfAnEarlierReading_IsMadeAgainInItsPlace_WithTheRowsOfTheRefreshedCatalog() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var references = studio.Services.GetRequiredService<ReferenceGroupService>();
		CatalogCategory category = WithDescriptions(catalog);

		catalog.SelectedCategory = category;
		catalog.OpenAsTable();
		await SettleAsync(studio);

		EditorTab stale = ReferenceGroupOf(references).Tabs.Single();

		// A definition makes the strip two tabs, with the table first.
		catalog.SelectedRow = category.Rows[0];
		catalog.OpenDescription();
		await SettleAsync(studio);

		await catalog.RefreshAsync();

		CatalogCategory refreshed = catalog.Categories.First(candidate => candidate.Catalog.Id == category.Catalog.Id);

		Assert.AreNotSame(category, refreshed, "The refresh read the catalog again.");

		catalog.SelectedCategory = refreshed;
		catalog.OpenAsTable();
		await SettleAsync(studio);

		EditorTab fresh = ShownIn(ReferenceGroupOf(references));

		Assert.IsFalse(stale.IsOpen, "The table of the earlier reading was closed.");
		Assert.AreSame(refreshed, ViewOf(fresh).Category, "The new table shows the rows of the refreshed catalog.");
		Assert.AreEqual(refreshed.Rows.Count, ViewOf(fresh).Grid.Items.Count);
		Assert.AreEqual(0, ReferenceGroupOf(references).Tabs.ToList().IndexOf(fresh), "It stands where the old table stood.");
	});

	[TestMethod]
	public void ADoubleClickOnARowOfTheTable_ShowsItsDefinitionBesideTheTable() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var references = studio.Services.GetRequiredService<ReferenceGroupService>();
		DocumentSession documents = studio.Services.GetRequiredService<DocumentSession>();
		CatalogCategory category = WithDescriptions(catalog);

		catalog.SelectedCategory = category;
		catalog.OpenAsTable();
		await IdleAsync(studio);

		EditorTab table = ReferenceGroupOf(references).Tabs.Single();
		CatalogTableView view = ViewOf(table);

		// The user works in the table: its tab is the active one.
		documents.Layout.Activate(table);

		// The table is shown in a window of its own here, so its rows exist.
		var window = new Window { Width = 900, Height = 500 };

		try
		{
			Detach(view);
			window.Content = view;
			window.Show();
			window.UpdateLayout();

			if (view.Grid.ItemContainerGenerator.ContainerFromIndex(1) is not DataGridRow { Item: CatalogRowItem item } row)
				throw new InvalidOperationException("The row was not made.");

			// A control raises its own double click (the event is direct), with the element under the pointer as its source.
			view.Grid.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = Control.MouseDoubleClickEvent, Source = row });
			await SettleAsync(studio);

			Assert.IsTrue(table.IsOpen);
			Assert.AreEqual(item.Identity, DocumentSession.GetTitle(ShownIn(ReferenceGroupOf(references))), "The definition of the row is the tab that the group shows.");
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	[TestMethod]
	public void EnterAndTheContextMenuOnARowOfTheTable_ShowTheDefinition() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var references = studio.Services.GetRequiredService<ReferenceGroupService>();
		CatalogCategory category = WithDescriptions(catalog);

		catalog.SelectedCategory = category;
		catalog.OpenAsTable();
		await IdleAsync(studio);

		CatalogTableView view = ViewOf(ReferenceGroupOf(references).Tabs.Single());

		view.Grid.SelectedItem = category.Rows[2];
		view.Grid.InputBindings.OfType<KeyBinding>().Single(static binding => binding.Key == Key.Return && binding.Modifiers == ModifierKeys.None).Command.Execute(null);
		await SettleAsync(studio);

		Assert.AreEqual(category.Rows[2].Identity, DocumentSession.GetTitle(ShownIn(ReferenceGroupOf(references))), "Enter shows the definition of the selected row.");

		// The context menu has the item of the pane, with the same label.
		view.Grid.SelectedItem = category.Rows[3];

		ContextMenu menu = view.CreateRowMenu() ?? throw new InvalidOperationException("The row has no menu.");
		var item = (MenuItem)menu.Items[^1];

		Assert.AreEqual(catalog.OpenDescriptionLabel, item.Header);
		Assert.IsTrue(item.Icon is Image { Source: { } icon } && ReferenceEquals(icon, IconSources.Load(IconId.Parse(CatalogMenuIcons.Description))), "The table menu shows the same icon as the pane menu.");
		Assert.IsTrue(menu.Items.OfType<MenuItem>().Take(menu.Items.OfType<MenuItem>().Count() - 1).All(static copy => copy.Icon is Image), "The copy items of the table menu have the icon too.");

		item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
		await SettleAsync(studio);

		Assert.AreEqual(category.Rows[3].Identity, DocumentSession.GetTitle(ShownIn(ReferenceGroupOf(references))));
	});

	[TestMethod]
	public void ADescriptionThatOpensAfterATableWasActive_LeavesTheFocusInTheSearchBox() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var references = studio.Services.GetRequiredService<ReferenceGroupService>();
		DocumentSession documents = studio.Services.GetRequiredService<DocumentSession>();
		CatalogCategory category = WithDescriptions(catalog);

		studio.Show();
		catalog.SelectedCategory = category;
		catalog.OpenAsTable();
		await SettleAsync(studio);

		// The user worked in the table, then went to the pane: the layout still has the table as the active tab, which says nothing about the focus.
		EditorTab table = ReferenceGroupOf(references).Tabs.Single();

		documents.Layout.Activate(table);
		await SettleAsync(studio);

		// The focus is in the search box of the pane.
		var view = Descendants<ScriptCatalogView>(studio.View).Single();

		Assert.IsTrue(view.Search.Focus(), "The search box takes the focus.");
		Assert.IsTrue(view.Search.IsKeyboardFocusWithin, "The search box has the keyboard focus.");

		catalog.SelectedRow = category.Rows[0];
		catalog.OpenDescriptionCommand.Execute(null);
		await SettleAsync(studio);

		Assert.AreEqual(category.Rows[0].Identity, DocumentSession.GetTitle(ShownIn(ReferenceGroupOf(references))), "The definition is shown.");
		Assert.IsTrue(view.Search.IsKeyboardFocusWithin, "The definition did not take the focus from the search box.");
	});

	[TestMethod]
	public void TheTableAndADefinitionShareTheReferenceGroup_RenderedOnDark() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		CatalogCategory category = WithLongText(catalog);

		studio.Show();
		catalog.SelectedCategory = category;
		catalog.OpenAsTable();
		catalog.SelectedRow = category.Rows[0];
		catalog.OpenDescription();
		await SettleAsync(studio);
		WpfTestHost.Flush();
		studio.View.UpdateLayout();

		_ = studio.Render("reference-group-table-and-definition", DarkUI.WPF.Theme.Dark);
	});

	private static async Task SetOpenModeAsync(StudioHarness studio, string mode)
		=> _ = await studio.Services.GetRequiredService<ISettings>().SetAsync(StudioSettings.CatalogItemsOpenIn, mode);

	private static string[] TitlesIn(EditorGroup group)
		=> [.. group.Tabs.Select(DocumentSession.GetTitle)];

	[TestMethod]
	public void WithOnePreviewTab_ADoubleClickOnItemsKeepsNoTab() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var references = studio.Services.GetRequiredService<ReferenceGroupService>();
		CatalogCategory category = WithDescriptions(catalog);

		Assert.AreEqual(StudioSettings.CatalogOnePreviewTab, studio.Services.GetRequiredService<ISettings>().Get(StudioSettings.CatalogItemsOpenIn), "One preview tab is the default.");

		catalog.SelectedCategory = category;
		catalog.SelectedRow = category.Rows[0];
		catalog.OpenDescription();
		await SettleAsync(studio);

		catalog.SelectedRow = category.Rows[1];
		catalog.OpenDescription();
		await SettleAsync(studio);

		EditorGroup group = ReferenceGroupOf(references);

		CollectionAssert.AreEqual(new[] { category.Rows[1].Identity }, TitlesIn(group), "The second item replaced the first.");
		Assert.IsTrue(ShownIn(group).IsPreview);
	});

	[TestMethod]
	public void WithTheirOwnTabs_TwoItemsOpenedByDoubleClickAreTwoKeptTabs() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var references = studio.Services.GetRequiredService<ReferenceGroupService>();
		CatalogCategory category = WithDescriptions(catalog);

		await SetOpenModeAsync(studio, StudioSettings.CatalogOwnTabs);

		catalog.SelectedCategory = category;
		catalog.SelectedRow = category.Rows[0];
		catalog.OpenDescription();
		await SettleAsync(studio);

		catalog.SelectedRow = category.Rows[1];
		catalog.OpenDescription();
		await SettleAsync(studio);

		EditorGroup group = ReferenceGroupOf(references);

		CollectionAssert.AreEqual(new[] { category.Rows[0].Identity, category.Rows[1].Identity }, TitlesIn(group));
		Assert.IsTrue(group.Tabs.All(static tab => !tab.IsPreview), "A double click keeps the tab.");
		Assert.IsTrue(IsSelectedInDock(studio, group.Tabs[1]), "The item that was opened last is shown.");
	});

	[TestMethod]
	public void WithTheirOwnTabs_ASingleClickReplacesOnlyThePreviewTab_AndADoubleClickKeepsIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var references = studio.Services.GetRequiredService<ReferenceGroupService>();
		CatalogCategory category = WithDescriptions(catalog);

		await SetOpenModeAsync(studio, StudioSettings.CatalogOwnTabs);

		catalog.SelectedCategory = category;
		catalog.SelectedRow = category.Rows[0];
		catalog.OpenDescription();
		await SettleAsync(studio);

		// With the Description toggle on, the selection is a single click: it shows the item in the preview tab.
		catalog.IsDescriptionOpen = true;
		catalog.SelectedRow = category.Rows[1];
		await SettleAsync(studio);

		EditorGroup group = ReferenceGroupOf(references);

		CollectionAssert.AreEqual(new[] { category.Rows[0].Identity, category.Rows[1].Identity }, TitlesIn(group));
		Assert.IsFalse(group.Tabs[0].IsPreview);
		Assert.IsTrue(group.Tabs[1].IsPreview, "A single click shows the item in the preview tab.");

		catalog.SelectedRow = category.Rows[2];
		await SettleAsync(studio);

		CollectionAssert.AreEqual(new[] { category.Rows[0].Identity, category.Rows[2].Identity }, TitlesIn(group), "The next single click replaced only the preview tab.");

		// The double click on the item that the preview tab shows keeps that tab, and the next item opens beside it.
		EditorTab preview = group.Tabs[1];

		catalog.OpenDescription();
		await SettleAsync(studio);

		Assert.IsFalse(preview.IsPreview);
		Assert.AreEqual(2, group.Tabs.Count, "No tab was added: the preview tab itself was kept.");

		catalog.SelectedRow = category.Rows[3];
		await SettleAsync(studio);

		CollectionAssert.AreEqual(new[] { category.Rows[0].Identity, category.Rows[2].Identity, category.Rows[3].Identity }, TitlesIn(group));
		Assert.IsTrue(preview.IsOpen);
	});

	[TestMethod]
	public void WithTheirOwnTabs_ALookupIsAPreviewTab_AndKeepOpenKeepsIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var references = studio.Services.GetRequiredService<ReferenceGroupService>();
		var descriptions = studio.Services.GetRequiredService<ReferenceDescriptionService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		CatalogCategory category = WithDescriptions(catalog);

		await SetOpenModeAsync(studio, StudioSettings.CatalogOwnTabs);

		EditorTab lookedUp = descriptions.OpenEntry(category, category.Rows[0]);

		await SettleAsync(studio);

		Assert.IsTrue(lookedUp.IsPreview, "A lookup shows the item in the preview tab.");

		// The Keep Open command of the tab menu keeps the tab that is active.
		documents.Layout.Activate(lookedUp);

		var host = studio.Provider.GetRequiredService<CommandHost>();

		Assert.IsTrue(host.CanRun(StudioCommandIds.TabKeepOpen));
		Assert.AreEqual(CommandRunOutcome.Completed, (await host.RunAsync(new CommandRunRequest(StudioCommandIds.TabKeepOpen))).Outcome);
		Assert.IsFalse(lookedUp.IsPreview);
		Assert.IsFalse(host.CanRun(StudioCommandIds.TabKeepOpen), "A kept tab has nothing to keep.");

		_ = descriptions.OpenEntry(category, category.Rows[1]);
		await SettleAsync(studio);

		CollectionAssert.AreEqual(new[] { category.Rows[0].Identity, category.Rows[1].Identity }, TitlesIn(ReferenceGroupOf(references)));
		Assert.IsTrue(lookedUp.IsOpen);
	});

	[TestMethod]
	public void SwitchingTheSetting_LeavesTheOpenTabsAlone() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var references = studio.Services.GetRequiredService<ReferenceGroupService>();
		CatalogCategory category = WithDescriptions(catalog);

		catalog.SelectedCategory = category;

		// One preview tab: the item is the preview tab.
		catalog.SelectedRow = category.Rows[0];
		catalog.OpenDescription();
		await SettleAsync(studio);

		EditorGroup group = ReferenceGroupOf(references);
		EditorTab first = group.Tabs.Single();

		// To their own tabs: the preview tab stays a preview tab, and each item that is opened from now on is a tab beside it.
		await SetOpenModeAsync(studio, StudioSettings.CatalogOwnTabs);

		Assert.IsTrue(first.IsOpen);
		Assert.IsTrue(first.IsPreview, "The tab that is open is not touched by the switch.");

		catalog.SelectedRow = category.Rows[1];
		catalog.OpenDescription();
		await SettleAsync(studio);
		catalog.SelectedRow = category.Rows[2];
		catalog.OpenDescription();
		await SettleAsync(studio);

		CollectionAssert.AreEqual(new[] { category.Rows[0].Identity, category.Rows[1].Identity, category.Rows[2].Identity }, TitlesIn(group), "An open request adds a tab; it replaces no preview tab.");
		Assert.IsTrue(first.IsPreview);

		EditorTab second = group.Tabs[1];
		EditorTab third = group.Tabs[2];

		// Back to one preview tab: the two kept tabs stay, and the next item replaces the preview tab that is there.
		await SetOpenModeAsync(studio, StudioSettings.CatalogOnePreviewTab);

		Assert.IsFalse(second.IsPreview);
		Assert.IsFalse(third.IsPreview);

		catalog.SelectedRow = category.Rows[3];
		catalog.OpenDescription();
		await SettleAsync(studio);
		catalog.SelectedRow = category.Rows[4];
		catalog.OpenDescription();
		await SettleAsync(studio);

		CollectionAssert.AreEqual(new[] { category.Rows[4].Identity, category.Rows[1].Identity, category.Rows[2].Identity }, TitlesIn(group), "The preview tab was replaced in its place, twice; the kept tabs stayed.");
		Assert.IsFalse(first.IsOpen);
		Assert.IsTrue(second.IsOpen && third.IsOpen);
		Assert.IsTrue(group.Tabs[0].IsPreview);
	});

	[TestMethod]
	public void TheirOwnTabs_ATableRowOpensAKeptTab_AndTwoRowsAreTwoTabs() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var references = studio.Services.GetRequiredService<ReferenceGroupService>();
		CatalogCategory category = WithDescriptions(catalog);

		await SetOpenModeAsync(studio, StudioSettings.CatalogOwnTabs);

		catalog.SelectedCategory = category;
		catalog.OpenAsTable();
		await SettleAsync(studio);

		CatalogTableView table = ViewOf(ReferenceGroupOf(references).Tabs.Single());

		// A double click or Enter on a row of the table opens the definition; the table is one tab and each row another.
		table.Grid.SelectedItem = category.Rows[0];
		table.OpenSelected();
		await SettleAsync(studio);

		table.Grid.SelectedItem = category.Rows[1];
		table.OpenSelected();
		await SettleAsync(studio);

		EditorGroup group = ReferenceGroupOf(references);

		Assert.AreEqual(3, group.Tabs.Count);
		Assert.IsTrue(group.Tabs.All(static tab => !tab.IsPreview));
		CollectionAssert.AreEqual(new[] { category.Rows[0].Identity, category.Rows[1].Identity }, TitlesIn(group).Skip(1).ToArray());
	});

	[TestMethod]
	public void VariablePlaceholders_ShowTheTextFirstAndTheCodeNextToIt_InThePaneTheTableAndTheTitle() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var references = studio.Services.GetRequiredService<ReferenceGroupService>();
		CatalogCategory category = catalog.Categories.Single(static category => category.Catalog.Id == "variablePlaceholders");

		Assert.AreEqual("Text1", category.Rows[0].Identity, "The text is the name of the entry, in the order of the source.");
		CollectionAssert.AreEqual(new[] { "Text1", "#0020" }, category.Rows[0].Values.ToArray());
		Assert.AreEqual(1, category.DefaultCopyIndex, "Ctrl+C copies the code, which is what a script writes.");

		// The pane: the text is the first column and the code the second.
		var view = new ScriptCatalogView(catalog);
		var window = new Window { Content = view, Width = 330, Height = 640 };

		catalog.SelectedCategory = category;
		window.Show();
		await SettleAsync(studio);

		Assert.AreEqual("Description", view.RowGrid.Columns[0].Header);
		Assert.AreEqual("Variable", view.RowGrid.Columns[1].Header);

		_ = ThemeTestKit.Render(view, 330.0, 640.0, "catalog-variable-placeholders-pane", DarkUI.WPF.Theme.Dark);

		Detach(view);
		window.Close();

		// The table and the title of the definition.
		studio.Show();
		catalog.OpenAsTable();
		await SettleAsync(studio);

		CatalogTableView table = ViewOf(ReferenceGroupOf(references).Tabs.Single());

		Assert.AreEqual("Description", table.Grid.Columns[0].Header);
		Assert.AreEqual("Variable", table.Grid.Columns[1].Header);

		WpfTestHost.Flush();
		studio.View.UpdateLayout();

		_ = studio.Render("catalog-variable-placeholders-table", DarkUI.WPF.Theme.Dark);

		table.Grid.SelectedItem = category.Rows[0];
		table.OpenSelected();
		await SettleAsync(studio);
		WpfTestHost.Flush();
		studio.View.UpdateLayout();

		Assert.AreEqual("Text1", DocumentSession.GetTitle(ShownIn(ReferenceGroupOf(references))), "The title of the definition is the text.");

		_ = studio.Render("catalog-variable-placeholders-definition", DarkUI.WPF.Theme.Dark);
	});

	[TestMethod]
	public void TheTwoOpenModes_RenderedOnDark() => WpfTestHost.RunAsync(async () =>
	{
		foreach (string mode in new[] { StudioSettings.CatalogOnePreviewTab, StudioSettings.CatalogOwnTabs })
		{
			await using StudioHarness studio = await StartAsync(new FakeClipboard());

			ScriptCatalogViewModel catalog = await LoadAsync(studio);
			CatalogCategory category = WithDescriptions(catalog);

			await SetOpenModeAsync(studio, mode);
			studio.Show();
			catalog.SelectedCategory = category;
			catalog.SelectedRow = category.Rows[0];
			catalog.OpenDescription();
			await SettleAsync(studio);
			catalog.SelectedRow = category.Rows[1];
			catalog.OpenDescription();
			await SettleAsync(studio);
			WpfTestHost.Flush();
			studio.View.UpdateLayout();

			// The Open request of the pane opens the item the way the setting says: one preview tab that the second item replaced, or a kept tab for each.
			EditorGroup group = ReferenceGroupOf(studio.Services.GetRequiredService<ReferenceGroupService>());

			if (mode == StudioSettings.CatalogOnePreviewTab)
			{
				CollectionAssert.AreEqual(new[] { category.Rows[1].Identity }, TitlesIn(group));
				Assert.IsTrue(group.Tabs[0].IsPreview);
			}
			else
			{
				CollectionAssert.AreEqual(new[] { category.Rows[0].Identity, category.Rows[1].Identity }, TitlesIn(group));
				Assert.IsTrue(group.Tabs.All(static tab => !tab.IsPreview));
			}

			Assert.IsTrue(studio.Render("catalog-open-mode-" + mode, DarkUI.WPF.Theme.Dark).PixelWidth > 0);
		}
	});

	[TestMethod]
	public void WithTheirOwnTabs_APalettePick_AndTheSelectionThatFollowsTheSearch_AreLooks_ThatReplaceThePreviewTab() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var references = studio.Services.GetRequiredService<ReferenceGroupService>();
		var descriptions = studio.Services.GetRequiredService<ReferenceDescriptionService>();
		var provider = new ScriptCatalogQuickPickProvider(catalog, descriptions, studio.Services.GetRequiredService<ILocalizationService>());
		CatalogCategory category = WithDescriptions(catalog);

		await SetOpenModeAsync(studio, StudioSettings.CatalogOwnTabs);

		// The pick of the palette: a preview tab, which the next pick replaces.
		IReadOnlyList<QuickPickItem> items = await provider.GetItemsAsync(new QuickPickRequest(string.Empty, []), CancellationToken.None);
		QuickPickItem[] picks = [.. items.Where(item => item.Tag is CatalogPick { Category: var picked } && ReferenceEquals(picked, category)).Take(2)];

		await provider.AcceptAsync(new QuickPickAcceptRequest(picks[0], "%" + picks[0].Label), CancellationToken.None);
		await SettleAsync(studio);

		EditorGroup group = ReferenceGroupOf(references);

		Assert.IsTrue(group.Tabs.Single().IsPreview, "A pick of the palette is a look.");

		await provider.AcceptAsync(new QuickPickAcceptRequest(picks[1], "%" + picks[1].Label), CancellationToken.None);
		await SettleAsync(studio);

		Assert.AreEqual(1, group.Tabs.Count, "The next pick replaced the preview tab.");
		Assert.IsTrue(group.Tabs.Single().IsPreview);

		// The search box narrows the rows, and the row that the user lands on while the Description toggle is on is a look too.
		catalog.SelectedCategory = category;
		catalog.IsDescriptionOpen = true;
		catalog.SearchText = category.Rows[2].Identity;
		catalog.ApplySearch();
		catalog.SelectedRow = catalog.Rows.First(row => row.Identity == category.Rows[2].Identity);
		await SettleAsync(studio);

		Assert.AreEqual(1, group.Tabs.Count, "The search did not add a tab.");
		Assert.AreEqual(category.Rows[2].Identity, TitlesIn(group).Single());
		Assert.IsTrue(group.Tabs.Single().IsPreview);
	});

	private static void Detach(FrameworkElement view)
	{
		if (view.Parent is ContentPresenter presenter)
			presenter.Content = null;
		else if (view.Parent is ContentControl control)
			control.Content = null;
		else if (view.Parent is Decorator decorator)
			decorator.Child = null;
	}

	private static bool IsSelectedInDock(StudioHarness studio, EditorTab tab)
		=> studio.View.Dock.Manager.Layout.Descendents().OfType<LayoutDocument>().Any(page => page.IsSelected && page.Title == DocumentSession.GetTitle(tab));

	[TestMethod]
	public void TheColumnsOfTheGrid_SortByNumberOrText_FromTheirSortKeys() => WpfTestHost.RunAsync(async () =>
	{
		var clipboard = new FakeClipboard();

		await using StudioHarness studio = await StartAsync(clipboard);

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		CatalogCategory category = catalog.Categories.First(static category => category.Catalog.Columns.Any(static column => column.Kind == ScriptCatalogColumnKind.Number));
		int number = category.Catalog.Columns.ToList().FindIndex(static column => column.Kind == ScriptCatalogColumnKind.Number);

		var view = new ScriptCatalogView(catalog);
		var window = new Window { Content = view, Width = 900, Height = 500 };

		catalog.SelectedCategory = category;
		window.Show();
		window.UpdateLayout();

		view.RowGrid.Items.SortDescriptions.Add(new SortDescription($"SortKeys[{number}]", ListSortDirection.Ascending));

		long?[] values = [.. view.RowGrid.Items.Cast<CatalogRowItem>().Select(row => TryNumber(row.Values[number]))];
		long?[] numeric = [.. values.Where(static value => value is not null)];

		Assert.IsTrue(numeric.Length > 2, category.Catalog.Title + " " + number + " " + string.Join("|", view.RowGrid.Items.Cast<CatalogRowItem>().Take(5).Select(row => row.Values[number])));
		CollectionAssert.AreEqual(numeric.OrderBy(static value => value).ToArray(), numeric, "A number sorts as a number, not as text: " + string.Join("|", values.Take(12)));

		window.Close();
	});

	// Ctrl+PageUp and Ctrl+PageDown switch the tab of a document, except where a control uses them itself: the category box of the catalog.
	[TestMethod]
	public void CtrlPageDownInTheCatalog_SwitchesTheCategory_AndLeavesTheTab() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		DocumentSession documents = studio.Services.GetRequiredService<DocumentSession>();
		string second = Path.Combine(studio.Root, "Second.txt");

		await File.WriteAllTextAsync(second, "two\r\n");
		_ = await documents.OpenAsync(second);

		studio.Show();
		await SettleAsync(studio);

		EditorTab shown = documents.Layout.ActiveTab!;
		ScriptCatalogView view = Descendants<ScriptCatalogView>(studio.View).Single();
		ComboBox categories = Descendants<ComboBox>(view).First();

		catalog.SelectedCategory = catalog.Categories[0];

		Assert.IsTrue(RoutedKey.Preview(categories, Key.PageDown, control: true), "The catalog takes the key.");
		Assert.AreSame(catalog.Categories[1], catalog.SelectedCategory, "The category changed.");
		Assert.AreSame(shown, documents.Layout.ActiveTab, "The tab stayed.");
	});

	// The whole pane cycles the categories on Ctrl+PageUp and Ctrl+PageDown, not the category box alone.
	[TestMethod]
	public void CtrlPageDownInTheSearchBoxAndInTheGrid_SwitchesTheCategory_AndLeavesTheTab() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		DocumentSession documents = studio.Services.GetRequiredService<DocumentSession>();
		string second = Path.Combine(studio.Root, "Second.txt");

		await File.WriteAllTextAsync(second, "two\r\n");
		_ = await documents.OpenAsync(second);

		studio.Show();
		await SettleAsync(studio);

		EditorTab shown = documents.Layout.ActiveTab ?? throw new InvalidOperationException("No tab is shown.");
		ScriptCatalogView view = Descendants<ScriptCatalogView>(studio.View).Single();

		catalog.SelectedCategory = catalog.Categories[0];

		Assert.IsTrue(RoutedKey.Preview(view.Search, Key.PageDown, control: true), "The search box lets the catalog take the key.");
		Assert.AreSame(catalog.Categories[1], catalog.SelectedCategory);

		Assert.IsTrue(RoutedKey.Preview(Descendants<DataGrid>(view).First(), Key.PageUp, control: true), "So does the grid.");
		Assert.AreSame(catalog.Categories[0], catalog.SelectedCategory);
		Assert.AreSame(shown, documents.Layout.ActiveTab, "The tab stayed.");
	});

	// The change of the category removes the cell that has the focus. The focus must stay in the pane, or the next key goes to the window and switches the tab.
	[TestMethod]
	public void CtrlPageDownInACellOfTheGrid_KeepsTheFocusInTheGrid_SoThatTheNextKeySwitchesTheCategoryToo() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);

		studio.Show();
		catalog.SelectedCategory = catalog.Categories[0];
		await SettleAsync(studio);

		ScriptCatalogView view = Descendants<ScriptCatalogView>(studio.View).Single();
		DataGrid grid = view.RowGrid;

		Assert.IsTrue(grid.Focus(), "The grid takes the focus.");
		grid.CurrentCell = new DataGridCellInfo(grid.Items[0], grid.Columns.First(static column => column.Visibility == Visibility.Visible));
		Assert.IsInstanceOfType(Keyboard.FocusedElement, typeof(DataGridCell), "A cell has the keyboard focus, as after a click.");

		for (int press = 1; press <= 3; press++)
		{
			CatalogCategory expected = catalog.Categories[press % catalog.Categories.Count];

			Assert.IsTrue(RoutedKey.Preview((FrameworkElement)Keyboard.FocusedElement, Key.PageDown, control: true), $"Press {press}: the catalog takes the key.");
			Assert.IsTrue(grid.IsKeyboardFocusWithin, $"Press {press}: the focus is in the grid at once.");
			await SettleAsync(studio);

			Assert.AreSame(expected, catalog.SelectedCategory, $"Press {press}: the category changed.");
			Assert.IsTrue(grid.IsKeyboardFocusWithin, $"Press {press}: the focus is in the grid when it has its new rows.");
		}
	});

	[TestMethod]
	public void CtrlPageDownInTheEditor_SwitchesTheTab() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		DocumentSession documents = studio.Services.GetRequiredService<DocumentSession>();
		string second = Path.Combine(studio.Root, "Second.txt");

		await File.WriteAllTextAsync(second, "two\r\n");
		_ = await documents.OpenAsync(second);

		studio.Show();
		await SettleAsync(studio);

		EditorTab shown = documents.Layout.ActiveTab!;

		Assert.IsTrue(RoutedKey.Preview(documents.ActiveView!.Editor.TextArea, Key.PageDown, control: true), "The studio takes the key.");
		Assert.AreNotSame(shown, documents.Layout.ActiveTab, "The other tab is shown.");
	});

	[TestMethod]
	public void MoveCategory_WrapsAround_AndKeepsTheFilterText() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);

		Assert.IsTrue(catalog.Categories.Count > 2);

		catalog.SelectedCategory = catalog.Categories[0];
		catalog.SearchText = "a";

		catalog.MoveCategory(-1);

		Assert.AreSame(catalog.Categories[^1], catalog.SelectedCategory, "Ctrl+PageUp on the first category goes to the last.");
		Assert.AreEqual("a", catalog.SearchText, "Switching the category keeps the search text.");

		catalog.MoveCategory(1);

		Assert.AreSame(catalog.Categories[0], catalog.SelectedCategory, "Ctrl+PageDown on the last category goes to the first.");
	});

	[TestMethod]
	public void TheWheelOverTheClosedBox_ChangesTheCategoryWhenFocused_AndOnHoverOnlyByTheAppSetting_AndTheOpenListScrollsByItself() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var view = new ScriptCatalogView(catalog);
		var window = new Window { Content = view, Width = 600, Height = 400 };

		window.Show();
		window.UpdateLayout();

		catalog.SelectedCategory = catalog.Categories[0];

		static void Wheel(ComboBox box, int delta)
			=> box.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, delta) { RoutedEvent = UIElement.PreviewMouseWheelEvent, Source = box });

		// An unfocused box leaves the wheel to the page.
		window.Focus();
		Wheel(view.Categories, -120);

		Assert.AreSame(catalog.Categories[0], catalog.SelectedCategory, "An unfocused box does not take the wheel.");

		// The app setting that Tomb Editor uses brings wheel-on-hover back.
		bool before = DarkUI.WPF.WheelBehavior.RequireFocus;

		try
		{
			DarkUI.WPF.WheelBehavior.RequireFocus = false;
			Wheel(view.Categories, -120);

			Assert.AreSame(catalog.Categories[1], catalog.SelectedCategory, "On hover when the app asks for it.");

			Wheel(view.Categories, 120);
		}
		finally
		{
			DarkUI.WPF.WheelBehavior.RequireFocus = before;
		}

		_ = view.Categories.Focus();

		Assert.IsTrue(view.Categories.IsKeyboardFocusWithin, "The box has the keyboard focus.");

		Wheel(view.Categories, -120);

		Assert.AreSame(catalog.Categories[1], catalog.SelectedCategory, "A wheel turn down goes to the next category.");

		Wheel(view.Categories, 120);

		Assert.AreSame(catalog.Categories[0], catalog.SelectedCategory, "A wheel turn up goes back.");

		view.Categories.IsDropDownOpen = true;
		Wheel(view.Categories, -120);

		Assert.AreSame(catalog.Categories[0], catalog.SelectedCategory, "The open list scrolls and does not change the category.");

		window.Close();
	});

	[TestMethod]
	public void NoCategoryName_IsClipped_InTheClosedBoxOfANarrowPane() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		var view = new ScriptCatalogView(catalog);
		var window = new Window { Content = view, Width = 300, Height = 400 };

		window.Show();

		var clipped = new List<string>();

		foreach (CatalogCategory category in catalog.Categories)
		{
			catalog.SelectedCategory = category;
			window.UpdateLayout();

			// The text of the closed box must fit the room the box gives it (the arrow takes about 30 DIP).
			double room = view.Categories.ActualWidth - 30.0;
			var formatted = new FormattedText(category.Display, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(view.Categories.FontFamily, view.Categories.FontStyle, view.Categories.FontWeight, view.Categories.FontStretch), view.Categories.FontSize, Brushes.Black, 1.0);

			if (formatted.Width > room)
				clipped.Add($"{category.Display} needs {formatted.Width:0} of {room:0}");
		}

		window.Close();

		Assert.AreEqual(0, clipped.Count, string.Join("; ", clipped));
	});

	private static long? TryNumber(string text)
	{
		string value = text.Trim();

		if (value.StartsWith('$') && long.TryParse(value[1..], System.Globalization.NumberStyles.HexNumber, null, out long hex))
			return hex;

		if (value.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && long.TryParse(value[2..], System.Globalization.NumberStyles.HexNumber, null, out hex))
			return hex;

		return long.TryParse(value, out long number) ? number : null;
	}

	[TestMethod]
	public void TheSearch_SplitsOnSpacesAndUnderscores_AndAnEmptyResultListsTheOtherCategories() => WpfTestHost.RunAsync(async () =>
	{
		var clipboard = new FakeClipboard();

		await using StudioHarness studio = await StartAsync(clipboard);

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		CatalogCategory category = catalog.Categories.First(static category => category.Rows.Any(static row => row.Identity.Split('_').Length > 2));
		CatalogRowItem row = category.Rows.First(static row => row.Identity.Split('_').Length > 2);
		string[] parts = row.Identity.Split('_');

		catalog.SelectedCategory = category;

		// The parts of a macro, in any order and separated by a space, find it.
		catalog.SearchText = parts[^1] + " " + parts[0];
		catalog.ApplySearch();

		Assert.IsTrue(catalog.Rows.Contains(row));

		// A word that only another category has: the empty result links to it, and the category stays.
		CatalogCategory other = catalog.Categories.First(candidate => !ReferenceEquals(candidate, category) && candidate.Rows.Any(candidateRow => !category.Rows.Any(own => own.SearchKey.Contains(candidateRow.Identity.ToLowerInvariant(), StringComparison.Ordinal)) && candidateRow.Identity.Length > 3 && !candidateRow.Identity.Contains('_', StringComparison.Ordinal)));
		CatalogRowItem unique = other.Rows.First(candidateRow => !category.Rows.Any(own => own.SearchKey.Contains(candidateRow.Identity.ToLowerInvariant(), StringComparison.Ordinal)) && candidateRow.Identity.Length > 3 && !candidateRow.Identity.Contains('_', StringComparison.Ordinal));

		catalog.SearchText = unique.Identity;
		catalog.ApplySearch();

		Assert.AreEqual(0, catalog.Rows.Count);
		Assert.IsTrue(catalog.HasNoMatch);
		Assert.IsTrue(catalog.OtherMatches.Any(link => ReferenceEquals(link.Category, other)));
		Assert.AreSame(category, catalog.SelectedCategory, "A search never switches the category by itself.");

		catalog.ShowMatches(catalog.OtherMatches.First(link => ReferenceEquals(link.Category, other)));

		Assert.AreSame(other, catalog.SelectedCategory);
		Assert.AreEqual(unique.Identity, catalog.SearchText, "The search text stays.");
		Assert.IsTrue(catalog.Rows.Contains(unique));

		catalog.SearchText = string.Empty;

		Assert.AreEqual(other.Rows.Count, catalog.Rows.Count);
	});

	[TestMethod]
	public void EnterInTheSearchBox_AppliesTheSearchAndSelectsNothing_AndDownGoesToTheFirstMatch() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard());

		ScriptCatalogViewModel catalog = await LoadAsync(studio);

		studio.Show();
		await SettleAsync(studio);

		var view = Descendants<ScriptCatalogView>(studio.View).Single();
		int requests = 0;

		catalog.DescriptionRequested += (_, _) => requests++;
		_ = view.Search.Focus();
		view.Search.SetCurrentValue(TextBox.TextProperty, catalog.Rows[^1].Identity);

		Assert.IsTrue(SyntheticKeyEvents.Press(view.Search, Key.Enter));
		Assert.AreEqual(view.Search.Text, catalog.SearchText);
		Assert.IsNull(catalog.SelectedRow);
		Assert.AreEqual(0, requests, "Enter in the box opens no description.");

		Assert.IsTrue(SyntheticKeyEvents.Press(view.Search, Key.Down));
		Assert.AreSame(catalog.Rows[0], catalog.SelectedRow);
	});

	[TestMethod]
	public void ANarrowPane_HidesTheLowPriorityColumns_AndAWidePaneShowsThemAllWithNoDetails() => WpfTestHost.RunAsync(async () =>
	{
		var clipboard = new FakeClipboard();

		await using StudioHarness studio = await StartAsync(clipboard);

		ScriptCatalogViewModel catalog = await LoadAsync(studio);
		CatalogCategory category = catalog.Categories.OrderByDescending(static category => category.GridColumns.Count).First();
		var view = new ScriptCatalogView(catalog);
		var window = new Window { Content = view, Width = 300, Height = 400 };

		Assert.IsTrue(category.GridColumns.Count >= 3, "The category with the most columns has at least three.");

		catalog.SelectedCategory = category;
		window.Show();

		try
		{
			window.UpdateLayout();
			DataGridColumnPriority.Update(view.RowGrid);

			DataGridColumn[] visible = [.. view.RowGrid.Columns.Where(static column => column.Visibility == Visibility.Visible)];

			Assert.IsTrue(visible.Length is >= 1 and <= 2, "At 300 only the identity and one more: " + visible.Length);
			string identity = category.Catalog.Columns.Single(static column => column.Kind == ScriptCatalogColumnKind.Identity).Header;

			Assert.IsTrue(visible.Any(column => column.Header.ToString() == identity), "The identity is never hidden.");
			Assert.AreEqual(category.GridColumns.Count - visible.Length, DataGridColumnPriority.GetHiddenColumns(view.RowGrid).Count);
			Assert.AreEqual(DataGridRowDetailsVisibilityMode.VisibleWhenSelected, view.RowGrid.RowDetailsVisibilityMode);

			// The values of the hidden columns of the selected row are what the details list, and any of them can become the current column.
			IReadOnlyList<HiddenColumnValue> hidden = DataGridColumnPriority.GetHiddenValues(view.RowGrid, category.Rows[0]);

			Assert.AreEqual(DataGridColumnPriority.GetHiddenColumns(view.RowGrid).Count, hidden.Count);
			Assert.IsTrue(hidden.All(static value => value.Column is not null));

			window.Width = 900;
			window.UpdateLayout();
			DataGridColumnPriority.Update(view.RowGrid);

			Assert.IsTrue(view.RowGrid.Columns.All(static column => column.Visibility == Visibility.Visible), "At 900 every column is shown.");
			Assert.AreEqual(0, DataGridColumnPriority.GetHiddenColumns(view.RowGrid).Count);
			Assert.AreEqual(DataGridRowDetailsVisibilityMode.Collapsed, view.RowGrid.RowDetailsVisibilityMode, "A wide pane has no row details.");
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	public void TheKeywordOfAHover_IsTheFlagOfAValue_TheSymbolOfAWord_AndAMissingHoverMeansAValueTheLanguageCouldNotPlace()
	{
		// A hexadecimal value that the language placed in a flag: the symbol of the hover is the flag, whatever the text says.
		var placed = new HoverInformation("Anything, in any language") { SymbolName = "FLAG_NAME" };

		Assert.AreEqual("FLAG_NAME", ReferenceDescriptionService.KeywordOf(placed, "$0004"));

		var command = new HoverInformation("The \"Legend\" Command.") { SymbolName = "Legend" };

		Assert.AreEqual("Legend", ReferenceDescriptionService.KeywordOf(command, "Legend"));

		// No hover: a value the language could not place keeps its text (the missing-description message says so); a plain word is none of the catalog's business.
		Assert.AreEqual("$4000", ReferenceDescriptionService.KeywordOf(null, "$4000"));
		Assert.AreEqual("12", ReferenceDescriptionService.KeywordOf(null, "12"));
		Assert.IsNull(ReferenceDescriptionService.KeywordOf(null, "Hello"));
	}

	[TestMethod]
	public void TheHoverCard_OffersOpenInScriptCatalog_OnlyForASymbolTheCatalogDoesNotList_AndTheLinkSaysSo() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FakeClipboard(), "[Level]\r\nLegend= Hello\r\n");

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var catalog = studio.Services.GetRequiredService<ScriptCatalogViewModel>();
		var group = studio.Services.GetRequiredService<ReferenceGroupService>();
		DocumentUri script = documents.Layout.ActiveTab!.DocumentUri;

		Assert.IsNotNull(documents.HoverLinkFactory, "The Script Catalog hooks into the hover cards.");

		var command = new HoverInformation("The \"Legend\" Command.") { SymbolName = "Legend" };
		var unknown = new HoverInformation("A word of the language that no row lists.") { SymbolName = "NotInTheCatalog" };

		await catalog.LoadAsync();

		Assert.IsNull(documents.HoverLinkFactory(script, command), "Go to Definition opens the entry of a listed command, so the card does not repeat it.");
		Assert.IsNull(documents.HoverLinkFactory(script, new HoverInformation("a section") { SymbolName = "[Level]" }), "A listed header has its entry too.");
		Assert.IsNull(documents.HoverLinkFactory(script, new HoverInformation("no symbol")), "A hover with no symbol gets no link.");

		ScriptHoverLink link = documents.HoverLinkFactory(script, unknown)!;

		Assert.AreEqual("Open in Script Catalog", link.Text);
		Assert.AreEqual("tide-catalog", link.Target.Scheme);
		Assert.IsTrue(await documents.HoverLinkOpener!(link.Target, CancellationToken.None));

		var content = (ReferenceTabContent)group.ReferenceGroup!.Tabs[0].Tag!;

		Assert.AreEqual("NotInTheCatalog", content.Title.TrimEnd(), "The lookup shows the missing-description text for it.");
		Assert.IsFalse(await documents.HoverLinkOpener(new Uri("https://example.com/"), CancellationToken.None), "A link that is not ours is not opened here.");
	});

	[TestMethod]
	public void F12OnACommand_OpensItsDescription_AndALaterLookupReusesTheTab() => WpfTestHost.RunAsync(async () =>
	{
		var clipboard = new FakeClipboard();

		await using StudioHarness studio = await StartAsync(clipboard, "[Level]\r\nLegend= Hello\r\nCustomize= CUST_X\r\n");

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var descriptions = studio.Services.GetRequiredService<ReferenceDescriptionService>();
		var group = studio.Services.GetRequiredService<ReferenceGroupService>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		var view = DocumentSession.GetView(documents.Layout.ActiveTab)!;

		Assert.IsTrue(commands.CanRun(StudioCommandIds.EditLookUpInCatalog), "A language with a hover provider offers the lookup.");

		view.Editor.CaretOffset = view.Editor.Text.IndexOf("Legend", StringComparison.Ordinal) + 2;

		Assert.IsTrue(await descriptions.LookupAsync(view), "The hover provider knows the command.");
		Assert.IsNotNull(group.ReferenceGroup);
		Assert.AreEqual(1, group.ReferenceGroup.Tabs.Count);

		string title = ((ReferenceTabContent)group.ReferenceGroup.Tabs[0].Tag!).Title;

		Assert.AreEqual("Legend", title.TrimEnd('='), true);

		// The place the user stays in is recorded, and a second lookup reuses the preview tab.
		view.Editor.CaretOffset = view.Editor.Text.IndexOf("Customize", StringComparison.Ordinal) + 2;

		Assert.IsTrue(await descriptions.LookupAsync(view));
		Assert.AreEqual(1, group.ReferenceGroup.Tabs.Count);
		Assert.AreEqual("Customize", ((ReferenceTabContent)group.ReferenceGroup.Tabs[0].Tag!).Title.TrimEnd('='), true);

		// A word that no catalog knows has nothing to say about: no tab changes.
		view.Editor.CaretOffset = view.Editor.Text.IndexOf("Hello", StringComparison.Ordinal) + 1;

		Assert.IsFalse(await descriptions.LookupAsync(view));
	});

	[TestMethod]
	public void F12IsGoToDefinition_WhichFallsBackToTheCatalog_AndTheLookupHasAChordOfItsOwn() => WpfTestHost.RunAsync(async () =>
	{
		var clipboard = new FakeClipboard();

		await using StudioHarness studio = await StartAsync(clipboard, "[Level]\r\nLegend= Hello\r\n");

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		var group = studio.Services.GetRequiredService<ReferenceGroupService>();
		var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

		Assert.AreEqual("F12", keys.GetDisplayText(StudioCommandIds.EditGoToDefinition));
		Assert.AreEqual("Ctrl+K, Ctrl+I", keys.GetDisplayText(StudioCommandIds.EditLookUpInCatalog));
		Assert.AreNotEqual("F12", keys.GetDisplayText(StudioCommandIds.EditGoToImplementation), "The go to commands keep their own keys.");

		// F12 on a command: it is no definition, so the description of the catalog opens, as in WinForms.
		ScriptEditorView view = documents.ActiveView!;

		view.Editor.CaretOffset = view.Editor.Text.IndexOf("Legend", StringComparison.Ordinal) + 2;

		Assert.IsTrue(commands.CanRun(StudioCommandIds.EditGoToDefinition));
		_ = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.EditGoToDefinition));

		Assert.IsNotNull(group.ReferenceGroup, "F12 on a command with no definition falls back to the Script Catalog.");

		_ = await documents.Closer.CloseAllAsync();

		Assert.IsFalse(commands.CanRun(StudioCommandIds.EditGoToDefinition), "With no editor open, there is no word.");
		Assert.IsFalse(commands.CanRun(StudioCommandIds.EditLookUpInCatalog));
	});
}
