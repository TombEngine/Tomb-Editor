using AvalonDock.Layout;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Docking;
using Nickelony.Toolkit.Docking.AvalonDock.Wpf;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using System.Text.Json.Nodes;
using System.Windows.Controls;
using System.Xml.Linq;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The named layouts: the built-in "Default" and "Classic", the guard around them, the View > Layout menu, Reset Layout, and the
/// layouts of the user.
/// </summary>
[TestClass]
public class LayoutTests
{
	[TestMethod]
	public void TheBuiltInLayoutsAreSeededAndNeverDeletedOrOverwritten() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		NamedLayoutStore layouts = studio.Provider.GetRequiredService<NamedLayoutStore>();

		CollectionAssert.AreEqual(new[] { "Default", "Classic" }, layouts.Names.ToArray());
		Assert.AreEqual("Default", studio.Services.GetRequiredService<StudioLayoutService>().ActiveName);
		Assert.IsNotNull(layouts.Find("Default"));
		Assert.IsNotNull(layouts.Find("classic"));

		Assert.IsFalse(layouts.Save("Default", new EditorLayoutState(), "<x/>"), "A built-in layout is never overwritten.");
		Assert.IsFalse(layouts.Save(" classic ", new EditorLayoutState(), "<x/>"));
		Assert.IsFalse(layouts.Delete("Default"), "A built-in layout is never deleted.");
		Assert.IsFalse(layouts.Delete("Classic"));
		Assert.IsFalse(layouts.Delete("not there"));
		Assert.AreEqual(2, layouts.Names.Count);
	});

	[TestMethod]
	public void TheDefaultLayoutHasNoLeftColumnAndSplitsTheRightColumn() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		StudioLayoutService layouts = studio.Services.GetRequiredService<StudioLayoutService>();

		Assert.IsTrue(layouts.Switch("Default"));
		WpfTestHost.Flush();

		LayoutAnchorablePane explorer = PaneOf(studio, StudioPaneIds.Explorer);
		LayoutAnchorablePane catalog = PaneOf(studio, StudioPaneIds.ScriptCatalog);
		LayoutAnchorablePane bottom = PaneOf(studio, StudioPaneIds.Problems);

		// The file explorer and the outline are tabs of one pane; the Script Catalog is the other half of the right column.
		Assert.AreSame(explorer, PaneOf(studio, StudioPaneIds.Outline));
		Assert.AreNotSame(explorer, catalog);
		Assert.AreSame(explorer.Parent, catalog.Parent);
		Assert.AreEqual(Orientation.Vertical, ((ILayoutOrientableGroup)explorer.Parent).Orientation);

		// The bottom group holds problems, output, find in files and references, and is not part of the right column.
		CollectionAssert.AreEquivalent(
			new[] { StudioPaneIds.Problems, StudioPaneIds.Output, StudioPaneIds.FindInFiles, StudioPaneIds.References },
			bottom.Children.Select(static child => child.ContentId).ToArray());

		// No pane stands left of the editor area: the first child of the root is not an anchorable pane or group.
		var root = studio.View.Dock.Manager.Layout.RootPanel;

		Assert.IsInstanceOfType(root.Children[0], typeof(LayoutPanel));
		Assert.IsInstanceOfType(root.Children[^1], typeof(ILayoutOrientableGroup));
	});

	[TestMethod]
	public void TheClassicLayoutPutsTheOutlineLeftTheExplorerRightAndOneBottomGroup() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		StudioLayoutService layouts = studio.Services.GetRequiredService<StudioLayoutService>();

		Assert.IsTrue(layouts.Switch("Classic"));
		WpfTestHost.Flush();

		var root = studio.View.Dock.Manager.Layout.RootPanel;

		// The bottom group spans the full width, as in the WinForms studio: the root is a vertical split of the row (left dock, documents, right dock) and the bottom group.
		Assert.AreEqual(Orientation.Vertical, root.Orientation);
		Assert.AreSame(PaneOf(studio, StudioPaneIds.ScriptCatalog), root.Children[^1]);

		var row = (LayoutPanel)root.Children[0];

		Assert.AreEqual(Orientation.Horizontal, row.Orientation);
		Assert.AreSame(PaneOf(studio, StudioPaneIds.Outline), row.Children[0]);
		Assert.AreSame(PaneOf(studio, StudioPaneIds.Explorer), row.Children[^1]);

		CollectionAssert.AreEqual(
			new[] { StudioPaneIds.ScriptCatalog, StudioPaneIds.Output, StudioPaneIds.FindInFiles, StudioPaneIds.Problems, StudioPaneIds.References },
			PaneOf(studio, StudioPaneIds.ScriptCatalog).Children.Select(static child => child.ContentId).ToArray());
		Assert.AreEqual("Classic", layouts.ActiveName);
	});

	[TestMethod]
	public void TheLayoutMenuListsTheLayoutsWithTheOneInForceChecked() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		MenuItem layout = LayoutMenu(studio);
		string[] headers = layout.Items.OfType<MenuItem>().Select(static item => MenuHeader.Of(item.Header)).ToArray();

		CollectionAssert.AreEqual(new[] { "Default", "Classic", "Reset Layout", "Save Layout As...", "Delete Layout" }, headers);
		Assert.IsTrue(layout.Items.OfType<MenuItem>().First().IsChecked, "The default layout is in force at the first start.");

		var commands = studio.Provider.GetRequiredService<CommandHost>();

		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ViewLayoutClassic))).Outcome);
		WpfTestHost.Flush();

		Assert.IsTrue(LayoutMenu(studio).Items.OfType<MenuItem>().Skip(1).First().IsChecked);
		Assert.AreEqual(CommandRunOutcome.Unavailable, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ViewLayoutDelete))).Outcome, "A built-in layout cannot be deleted.");
	});

	[TestMethod]
	public void ResetLayout_BringsBackAPanelThatWasHidden() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var dock = studio.View.Dock;
		var commands = studio.Provider.GetRequiredService<CommandHost>();

		Assert.IsTrue(dock.Presenter.IsPanelVisible(StudioPaneIds.Explorer));

		dock.Presenter.HidePanel(StudioPaneIds.Explorer);

		Assert.IsFalse(dock.Presenter.IsPanelVisible(StudioPaneIds.Explorer));

		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ViewLayoutReset))).Outcome);
		WpfTestHost.Flush();

		Assert.IsTrue(dock.Presenter.IsPanelVisible(StudioPaneIds.Explorer), "Reset Layout restores the layout in force.");
	});

	[TestMethod]
	public void ALayoutOfTheUserIsSavedSwitchedToKeptAndDeleted() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessages { Text = "My layout" };

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var commands = studio.Provider.GetRequiredService<CommandHost>();
		var dock = studio.View.Dock;
		NamedLayoutStore store = studio.Provider.GetRequiredService<NamedLayoutStore>();

		// Hide a panel, then save what stands under a name.
		dock.Presenter.HidePanel(StudioPaneIds.Outline);

		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ViewLayoutSave))).Outcome);
		WpfTestHost.Flush();

		CollectionAssert.AreEqual(new[] { "My layout" }, store.UserNames.ToArray());
		Assert.AreEqual("My layout", studio.Services.GetRequiredService<StudioLayoutService>().ActiveName);
		CollectionAssert.AreEqual(new[] { "Default", "Classic", "My layout", "Reset Layout", "Save Layout As...", "Delete Layout" }, LayoutMenu(studio).Items.OfType<MenuItem>().Select(static item => MenuHeader.Of(item.Header)).ToArray());

		// A built-in name is refused with a message and saves nothing.
		messages.Text = "classic";
		_ = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ViewLayoutSave));

		Assert.AreEqual(1, messages.Warnings);
		Assert.AreEqual(1, store.UserNames.Count);

		// What the user arranges in a layout of their own is kept when they leave it, and comes back when they return.
		dock.Presenter.ShowPanel(StudioPaneIds.Outline);
		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ViewLayoutClassic))).Outcome);
		WpfTestHost.Flush();
		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ViewLayoutUserPrefix + "1"))).Outcome);
		WpfTestHost.Flush();

		Assert.IsTrue(dock.Presenter.IsPanelVisible(StudioPaneIds.Outline), "The panel the user showed again was kept in the layout they left.");

		// The layout is written next to the settings of the user, and delete asks first.
		await WpfTestHost.WaitUntilAsync(() => File.Exists(Path.Combine(studio.UserFolder, "layouts.json")), "the layouts file is written");

		messages.Confirm = false;
		_ = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ViewLayoutDelete));

		Assert.AreEqual(1, store.UserNames.Count, "Declining the question keeps the layout.");

		messages.Confirm = true;

		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ViewLayoutDelete))).Outcome);
		WpfTestHost.Flush();

		Assert.AreEqual(0, store.UserNames.Count);
		Assert.AreEqual("Default", studio.Services.GetRequiredService<StudioLayoutService>().ActiveName, "The default layout takes the place of the deleted one.");
	});

	[TestMethod]
	public void ANamedLayoutThatWasInForceInAProjectWithoutACatalog_StillHasTheCatalogForTheNextProject() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessages { Text = "My layout" };

		// A TEN project: its language has no Script Catalog, so the layouts that are applied to it have none.
		StudioHarness ten = await StudioHarness.StartAsync(
			configure: services => services.AddSingleton<IMessageBoxService>(messages),
			gameVersion: TombLib.LevelData.TRVersion.Game.TombEngine,
			mainScriptName: "NotThere.lua",
			hasLanguageFile: false);

		Assert.IsFalse(ten.Services.GetRequiredService<ScriptCatalogCapability>().IsAvailable, "The language of the project has no catalog.");
		Assert.IsFalse(ten.View.Dock.Presenter.IsPanelVisible(StudioPaneIds.ScriptCatalog), "The pane is not shown for a language that has no catalog; the presenter does not put it back.");
		Assert.IsTrue(ten.View.Dock.Presenter.IsPanelVisible(StudioPaneIds.Outline), "The Outline takes its slot.");

		var commands = ten.Provider.GetRequiredService<CommandHost>();
		NamedLayoutStore store = ten.Provider.GetRequiredService<NamedLayoutStore>();

		// Save the arrangement that stands now, which is the default one without the catalog; then switch away, which keeps the layout of the user as it stands.
		_ = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ViewLayoutSave));
		_ = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ViewLayoutClassic));
		WpfTestHost.Flush();

		DockingNamedLayout stored = store.Find("My layout")!;

		StringAssert.Contains(stored.Panels, StudioPaneIds.ScriptCatalog, "What is stored for a layout is its canonical shape: the catalog is in it.");

		string root = await ten.StopAsync();

		// The next project is a TRNG one, whose language has a catalog: the layout of the user applies with it.
		await using StudioHarness trng = await StudioHarness.StartAsync(existingRoot: root);

		Assert.IsTrue(trng.Services.GetRequiredService<ScriptCatalogCapability>().IsAvailable);

		var trngCommands = trng.Provider.GetRequiredService<CommandHost>();

		_ = await trngCommands.RunAsync(new CommandRunRequest(StudioCommandIds.ViewLayoutUserPrefix + "1"));
		WpfTestHost.Flush();

		Assert.IsTrue(trng.View.Dock.Presenter.IsPanelVisible(StudioPaneIds.ScriptCatalog), "The catalog is where the layout of the user put it.");
	});

	[TestMethod]
	public void ALanguageWithoutACatalog_IsNotOfferedTheCatalogPane() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness ten = await StudioHarness.StartAsync(gameVersion: TombLib.LevelData.TRVersion.Game.TombEngine, mainScriptName: "NotThere.lua", hasLanguageFile: false);

		Assert.IsFalse(ten.Services.GetRequiredService<StudioPaneCatalog>().CreatePanels().Any(static panel => panel.Id == StudioPaneIds.ScriptCatalog));
		Assert.IsFalse(ten.View.Dock.Manager.Layout.Descendents().OfType<LayoutAnchorable>().Any(static anchorable => anchorable.ContentId == StudioPaneIds.ScriptCatalog));

		// Applying the stored Default layout, which holds the catalog, does not bring the pane back either.
		Assert.IsTrue(ten.Services.GetRequiredService<StudioLayoutService>().Switch("Default"));
		WpfTestHost.Flush();

		Assert.IsFalse(ten.View.Dock.Presenter.IsPanelVisible(StudioPaneIds.ScriptCatalog));
	});

	[TestMethod]
	public void AProjectWithoutACatalog_StoresTheCanonicalLayoutAgainInItsSecondSession()
		=> RunTwoSessionsOfAProjectWithoutACatalog(stripTheCatalogFromTheSavedSession: false);

	[TestMethod]
	public void AProjectWhoseSavedSessionHasNoCatalog_StillStoresTheCanonicalLayout()
		=> RunTwoSessionsOfAProjectWithoutACatalog(stripTheCatalogFromTheSavedSession: true);

	[TestMethod]
	public void TheLayoutsOfTheUserSurviveARestartAndTheBuiltInOnesAreSeededAgain() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessages { Text = "Wide" };
		StudioHarness first = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var commands = first.Provider.GetRequiredService<CommandHost>();

		_ = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ViewLayoutSave));

		Assert.AreEqual("Wide", first.Services.GetRequiredService<StudioLayoutService>().ActiveName);
		string text = string.Empty;

		// The file is replaced atomically in the background, so it is read until it holds the layout.
		await WpfTestHost.WaitUntilAsync(() => TryRead(Path.Combine(first.UserFolder, "layouts.json"), out text) && text.Contains("Wide", StringComparison.Ordinal), "the layouts file is written");

		// The file keeps the layout of the user only: the built-in layouts are made again at every start.

		StringAssert.Contains(text, "Wide");
		Assert.IsFalse(text.Contains("\"Classic\"", StringComparison.Ordinal), "The built-in layouts are not stored.");

		string root = await first.StopAsync();

		await using StudioHarness second = await StudioHarness.StartAsync(existingRoot: root);

		NamedLayoutStore store = second.Provider.GetRequiredService<NamedLayoutStore>();

		CollectionAssert.AreEqual(new[] { "Default", "Classic", "Wide" }, store.Names.ToArray());
	});

	[TestMethod]
	public void EveryPaneOfTheLayoutsIsOfferedWithATitleAndAnEmptyState() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		foreach (string id in StudioPaneIds.All)
		{
			var anchorable = studio.View.Dock.Manager.Layout.Descendents().OfType<LayoutAnchorable>().Single(candidate => candidate.ContentId == id);

			Assert.IsFalse(string.IsNullOrWhiteSpace(anchorable.Title) || anchorable.Title == "Title", $"The pane {id} has no title in TombIDE.json.");
			// The panes whose slice exists show its view; the others show their empty state until it does.
			string[] built = [.. studio.Services.GetServices<IStudioPaneContributor>().Select(static contributor => contributor.PaneId)];

			if (!built.Contains(id))
				Assert.IsInstanceOfType(anchorable.Content, typeof(PlaceholderPaneView), $"The pane {id} shows its empty state until its slice supplies the content.");
			else
				Assert.IsNotInstanceOfType(anchorable.Content, typeof(PlaceholderPaneView), $"The pane {id} shows the view of its slice.");
		}
	});

	[TestMethod]
	public void ASavedPanelText_DoesNotKeepTheTitlesOfAnotherLanguage() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		(EditorLayoutState editors, string panels) = studio.View.Dock.Capture();
		XDocument saved = XDocument.Parse(panels);

		foreach (XElement anchorable in saved.Descendants("LayoutAnchorable"))
			anchorable.SetAttributeValue("Title", "saved in another language");

		studio.View.Dock.Apply(editors, saved.ToString());

		LayoutAnchorable[] shown = [.. studio.View.Dock.Manager.Layout.Descendents().OfType<LayoutAnchorable>()];

		Assert.IsTrue(shown.Length > 0);

		foreach (LayoutAnchorable anchorable in shown)
			Assert.AreNotEqual("saved in another language", anchorable.Title, $"The pane {anchorable.ContentId} takes its title from the string table, which the library does when it restores the text.");
	});

	[TestMethod]
	public void TheBuiltInLayoutsPlaceEveryPaneOnceAfterItsAnchor()
	{
		foreach (string name in StudioLayoutPresets.BuiltInNames)
		{
			var seen = new List<string>();

			foreach (PanePlacement placement in StudioLayoutPresets.PlacementsOf(name))
			{
				Assert.IsTrue(placement.AnchorId is null || seen.Contains(placement.AnchorId), $"{name}: {placement.Id} stands beside a pane that is not added yet.");
				CollectionAssert.DoesNotContain(seen, placement.Id);

				seen.Add(placement.Id);
			}

			CollectionAssert.AreEquivalent(StudioPaneIds.All.ToArray(), seen);
		}
	}

	[TestMethod]
	public void TheDockStartsInTheDefaultArrangementBeforeAnyLayoutIsApplied() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		// The first placement is the Default layout's relations: the same panes and groups as the seeded text gives.
		var panes = studio.Services.GetRequiredService<StudioPaneCatalog>().CreatePanels();
		var catalog = panes.Single(static panel => panel.Id == StudioPaneIds.ScriptCatalog);
		var references = panes.Single(static panel => panel.Id == StudioPaneIds.References);

		Assert.AreEqual(StudioPaneIds.Explorer, catalog.AnchorId);
		Assert.AreEqual(DockedPanelRelationKind.Below, catalog.Relation);
		Assert.AreEqual(StudioPaneIds.Problems, references.AnchorId);
		Assert.AreEqual(DockedPanelRelationKind.TabbedWith, references.Relation);
	});

	// A TEN project (no catalog) is opened, closed and opened again; then a Switch and a Save As keep layouts of the user, and a TRNG project gets the catalog from them.
	private static void RunTwoSessionsOfAProjectWithoutACatalog(bool stripTheCatalogFromTheSavedSession) => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessages { Text = "First" };

		static Task<StudioHarness> StartTenAsync(ScriptedMessages messages, string? existingRoot)
			=> StudioHarness.StartAsync(
				configure: services => services.AddSingleton<IMessageBoxService>(messages),
				existingRoot: existingRoot,
				gameVersion: TombLib.LevelData.TRVersion.Game.TombEngine,
				mainScriptName: "NotThere.lua",
				hasLanguageFile: false);

		// Session 1: the user saves an arrangement, so the layout of the project is theirs.
		StudioHarness first = await StartTenAsync(messages, existingRoot: null);

		_ = await first.Provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest(StudioCommandIds.ViewLayoutSave));
		WpfTestHost.Flush();

		string root = await first.StopAsync();
		string layoutFile = Path.Combine(root, ".tide", "state", "layout.json");

		if (stripTheCatalogFromTheSavedSession)
		{
			// A session that an older build saved: the text has no catalog.
			JsonNode node = JsonNode.Parse(File.ReadAllText(layoutFile))!;
			string stripped = CatalogSlotLayout.ReplaceCatalogWithOutline((string)node["panels"]!, "Outline").Panels;

			Assert.IsFalse(stripped.Contains(StudioPaneIds.ScriptCatalog, StringComparison.Ordinal), "The probe text has no catalog.");

			node["panels"] = stripped;
			File.WriteAllText(layoutFile, node.ToJsonString());
		}
		else
		{
			StringAssert.Contains(File.ReadAllText(layoutFile), StudioPaneIds.ScriptCatalog, "The saved session of the project has the canonical shape, with the catalog.");
		}

		// Session 2: the layout of the project is applied; a Save As and a Switch keep what stands, in the canonical shape.
		await using StudioHarness second = await StartTenAsync(messages, root);

		Assert.AreEqual("First", second.Services.GetRequiredService<StudioLayoutService>().ActiveName, "The layout of the project is in force.");
		Assert.IsFalse(second.View.Dock.Presenter.IsPanelVisible(StudioPaneIds.ScriptCatalog), "The catalog is not shown in the project of a language that has none.");

		var commands = second.Provider.GetRequiredService<CommandHost>();
		NamedLayoutStore store = second.Provider.GetRequiredService<NamedLayoutStore>();

		messages.Text = "Second";
		_ = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ViewLayoutSave));
		_ = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ViewLayoutClassic));
		WpfTestHost.Flush();

		foreach (string name in new[] { "First", "Second" })
			StringAssert.Contains(store.Find(name)!.Panels, StudioPaneIds.ScriptCatalog, $"The layout '{name}' that a language with no catalog kept is the canonical one: the catalog is in it.");

		await second.StopAsync();

		// The next project is a TRNG one: the layout of the user brings the catalog.
		await using StudioHarness trng = await StudioHarness.StartAsync(existingRoot: root);

		Assert.IsTrue(trng.Services.GetRequiredService<StudioLayoutService>().Switch("First"));
		WpfTestHost.Flush();

		Assert.IsTrue(trng.View.Dock.Presenter.IsPanelVisible(StudioPaneIds.ScriptCatalog), "The catalog is where the layout of the user put it.");
	});

	private static bool TryRead(string path, out string text)
	{
		try
		{
			text = File.ReadAllText(path);

			return true;
		}
		catch (IOException)
		{
			text = string.Empty;

			return false;
		}
	}

	private static LayoutAnchorablePane PaneOf(StudioHarness studio, string id)
		=> (LayoutAnchorablePane)studio.View.Dock.Manager.Layout.Descendents().OfType<LayoutAnchorable>().Single(anchorable => anchorable.ContentId == id).Parent;

	private static MenuItem LayoutMenu(StudioHarness studio)
	{
		MenuItem view = studio.View.Menu.Items.OfType<MenuItem>().Single(static item => MenuHeader.Of(item.Header) == "View");

		return view.Items.OfType<MenuItem>().Single(static item => MenuHeader.Of(item.Header) == "Layout");
	}

	private sealed class ScriptedMessages : IMessageBoxService
	{
		public string Text { get; set; } = string.Empty;

		public bool Confirm { get; set; } = true;

		public int Warnings { get; private set; }

		public Task<MessageBoxOutcome> ShowAsync(
			string message,
			string? caption = null,
			MessageBoxButtons buttons = MessageBoxButtons.OK,
			MessageBoxIcon icon = MessageBoxIcon.None,
			MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.None,
			CancellationToken cancellationToken = default)
		{
			if (icon == MessageBoxIcon.Warning && buttons == MessageBoxButtons.OK)
				Warnings++;

			return Task.FromResult(buttons == MessageBoxButtons.YesNo ? (Confirm ? MessageBoxOutcome.Yes : MessageBoxOutcome.No) : MessageBoxOutcome.OK);
		}

		public Task<TOutcome> ShowAsync<TOutcome>(string message, string? caption, MessageBoxIcon icon, IReadOnlyList<MessageBoxButton<TOutcome>> buttons, CancellationToken cancellationToken = default)
			where TOutcome : struct
			=> throw new NotSupportedException();

		public Task<MessageBoxPromptResult> PromptAsync(string message, string? caption = null, MessageBoxPromptOptions? prompt = null, MessageBoxIcon icon = MessageBoxIcon.Question, CancellationToken cancellationToken = default)
			=> Task.FromResult(new MessageBoxPromptResult(MessageBoxOutcome.OK, Text));
	}
}
