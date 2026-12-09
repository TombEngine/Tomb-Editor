using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Commands.Surface;
using System.IO;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.Icons;
using TombLib.LevelData;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Tests.Parity;

/// <summary>
/// The icons of the menus (owner feedback F99): every command of a menu, a context menu or a toolbar shows the icon of the one table (<see cref="StudioCommandIcons"/>), or is bare on purpose,
/// so no context menu is missing the icons that the same commands have in the menu bar, and one verb has one picture whichever menu it is in.
/// </summary>
[TestClass]
public class ContextMenuIconTests
{
	private static readonly (string Name, TRVersion.Game Game, string MainScript, bool HasLanguageFile)[] s_engines =
	[
		("TR4", TRVersion.Game.TR4, "Script.txt", true),
		("TR3", TRVersion.Game.TR3, "Script.txt", true),
		("TR1X", TRVersion.Game.TR1X, "gameflow.json5", false),
		("TombEngine", TRVersion.Game.TombEngine, "Gameflow.lua", false)
	];

	// The tests that open menus use the two engines that differ in what the menus offer (IrisScript with its own entries, Lua with its server): a harness takes seconds to start.
	private static IEnumerable<(string Name, TRVersion.Game Game, string MainScript, bool HasLanguageFile)> MenuEngines
		=> s_engines.Where(static engine => engine.Name is "TR4" or "TombEngine");

	// The commands of the lanes that add their own entries (View Code and View Designer of the explorer and the string table, Keep Open of the catalog) get their icons when the lanes merge.
	private static readonly string[] s_pending = ["viewCode", "viewDesigner", "keepOpen"];

	// The groups of ids that mean one thing in different families of commands: the table must give each group one icon.
	private static readonly string[][] s_sameVerb =
	[
		["file.new", "explorer.newFile", "irisScript.newInclude"],
		["file.open", "explorer.openContainingFolder", "tab.openContainingFolder", "explorer.openProjectFolder"],
		["file.close", "tab.close"],
		["edit.undo", "explorer.undo", "view.layout.reset"],
		["edit.redo", "explorer.redo"],
		["edit.cut", "explorer.cut"],
		["edit.copy", "explorer.copy"],
		["edit.paste", "explorer.paste"],
		["edit.rename", "explorer.rename"],
		["explorer.delete", "edit.deleteLine", "view.layout.delete"],
		["edit.find", "search.findInFiles"],
		["edit.replace", "search.replaceInFiles"],
		["edit.findNext", "search.nextResult", "edit.moveLineDown"],
		["edit.findPrevious", "search.previousResult", "edit.moveLineUp"],
		["explorer.collapseAll", "outline.collapseAll"],
		["file.save", "view.layout.save"],
		["irisScript.openManual", "gameFlow.openManual", "gameFlow.openExtraCommandsManual", "help.luaBasics"]
	];

	private static Task<StudioHarness> StartAsync((string Name, TRVersion.Game Game, string MainScript, bool HasLanguageFile) engine)
		=> StudioHarness.StartAsync(
			seed: studio => File.WriteAllText(Path.Combine(studio.ScriptFolder, engine.MainScript), engine.MainScript.EndsWith(".lua", StringComparison.Ordinal) ? "-- gameflow\n" : "[Language]\r\n"),
			gameVersion: engine.Game,
			mainScriptName: engine.MainScript,
			hasLanguageFile: engine.HasLanguageFile);

	// A title of an item that opens a dialog or the palette ends with an ellipsis that the title of the command may lack.
	private static string Plain(string title)
		=> title.TrimEnd('.');

	private static bool IsPending(string commandId)
		=> s_pending.Any(part => commandId.Contains(part, StringComparison.OrdinalIgnoreCase));

	// The items of a menu and of its submenus, each with the path of the menu that holds it (empty for the menu bar).
	private static IEnumerable<(string Menu, MenuItem Item)> AllItems(ItemsControl menu, string path = "")
	{
		foreach (MenuItem item in menu.Items.OfType<MenuItem>())
		{
			yield return (path, item);

			string inner = path.Length == 0 ? MenuHeader.Of(item.Header) : path + "/" + MenuHeader.Of(item.Header);

			foreach ((string, MenuItem) entry in AllItems(item, inner))
				yield return entry;
		}
	}

	// A context menu fills itself when it opens.
	private static ContextMenu Open(StudioHarness studio, Func<IReadOnlyList<ContextMenuEntry>> entries)
	{
		ContextMenu menu = studio.Services.GetRequiredService<StudioSurfaceHost>().CreateContextMenu(entries) ?? throw new InvalidOperationException("The surface makes no menu.");

		menu.IsOpen = true;

		return menu;
	}

	private static void AssertShows(string where, string commandId, MenuItem item)
	{
		string? expected = StudioCommandIcons.Of(commandId);

		if (expected is null)
		{
			Assert.IsNull(item.Icon, $"{where}: {commandId} has no icon in the table.");

			return;
		}

		var image = item.Icon as Image ?? throw new AssertFailedException($"{where}: {commandId} shows no icon, the table says {expected}.");

		Assert.AreSame(IconSources.Load(IconId.Parse(expected)), image.Source, $"{where}: {commandId} shows another icon than {expected}.");
	}

	[TestMethod]
	public void EveryCommandOfAMenu_HasTheIconOfTheTable_OrIsBareOnPurpose_OnEveryEngine() => WpfTestHost.RunAsync(async () =>
	{
		var problems = new List<string>();

		foreach (var engine in s_engines)
		{
			await using StudioHarness studio = await StartAsync(engine);

			var host = studio.Provider.GetRequiredService<CommandHost>();
			var documents = studio.Services.GetRequiredService<DocumentSession>();
			var view = DocumentSession.GetView(documents.Layout.ActiveTab)!;
			var inMenus = new HashSet<string>(StringComparer.Ordinal);

			foreach (CommandDescriptor descriptor in host.Catalog.Descriptors)
			{
				if (descriptor.MenuPlacement is not null)
					_ = inMenus.Add(descriptor.Id);
			}

			inMenus.UnionWith(TabCommands.ContextMenuCommandIds);
			inMenus.UnionWith(ExplorerCommands.CommandIds);
			inMenus.UnionWith(studio.Services.GetRequiredService<EditorContextMenus>().CommandIdsOf(view).OfType<string>());

			foreach (CommandDescriptor descriptor in host.Catalog.Descriptors)
			{
				string? expected = StudioCommandIcons.Of(descriptor.Id);
				bool bare = StudioCommandIcons.IsBare(descriptor.Id);

				if (expected is not null && bare)
					problems.Add($"{engine.Name}: {descriptor.Id} has an icon and is in Bare.");
				else if (descriptor.IconKey != expected)
					problems.Add($"{engine.Name}: {descriptor.Id} shows {descriptor.IconKey ?? "no icon"}, the table says {expected ?? "none"}.");
				else if (expected is null && !bare && !IsPending(descriptor.Id) && inMenus.Contains(descriptor.Id))
					problems.Add($"{engine.Name}: {descriptor.Id} is in a menu and has neither an icon nor a place in Bare.");
			}
		}

		Assert.AreEqual(0, problems.Distinct().Count(), string.Join(Environment.NewLine, problems.Distinct()));
	});

	[TestMethod]
	public void EveryRowOfTheTable_NamesAnIconThatLoads_AndACommandOfAnEngine_AndEveryBareEntryIsOne() => WpfTestHost.RunAsync(async () =>
	{
		var ids = new HashSet<string>(StringComparer.Ordinal);

		foreach (var engine in s_engines)
		{
			await using StudioHarness studio = await StartAsync(engine);

			ids.UnionWith(studio.Provider.GetRequiredService<CommandHost>().Catalog.Descriptors.Select(static descriptor => descriptor.Id));
		}

		foreach ((string id, string icon) in StudioCommandIcons.All)
		{
			Assert.IsTrue(ids.Contains(id), id + " is a row of the icon table and no command of any engine.");
			Assert.IsNotNull(IconSources.Load(IconId.Parse(icon)), $"{id}: the icon {icon} loads.");
		}

		// A family (view.layout.user.* has no member until a user saves a layout) is not looked for.
		foreach (string entry in StudioCommandIcons.Bare.Where(static entry => !entry.EndsWith('*')))
			Assert.IsTrue(ids.Contains(entry), entry + " is in Bare and names no command of any engine.");
	});

	[TestMethod]
	public void OneVerbHasOneIcon_WhateverMenuItIsIn()
	{
		foreach (string[] group in s_sameVerb)
		{
			string[] icons = [.. group.Select(static id => StudioCommandIcons.Of(id) ?? "(none)").Distinct()];

			Assert.AreEqual(1, icons.Length, $"{string.Join(", ", group)} mean one thing and show {string.Join(" and ", icons)}.");
		}
	}

	[TestMethod]
	public void TheMenuBar_ShowsTheIconsOfTheTable_AndTheSubmenusShowNone() => WpfTestHost.RunAsync(async () =>
	{
		foreach (var engine in MenuEngines)
		{
			await using StudioHarness studio = await StartAsync(engine);

			var text = new StudioCommandText(studio.Provider.GetRequiredService<ILocalizationService>());
			var byPlace = new Dictionary<(string Menu, string Title), string>();

			foreach (CommandDescriptor descriptor in studio.Provider.GetRequiredService<CommandHost>().Catalog.Descriptors.Where(static descriptor => descriptor.MenuPlacement is not null))
			{
				string? title = text.GetTitle(descriptor) ?? descriptor.Title;

				if (title is not null)
					byPlace[(descriptor.MenuPlacement!.Container, Plain(title))] = descriptor.Id;
			}

			int checkedItems = 0;

			foreach ((string menu, MenuItem item) in AllItems(studio.View.Menu))
			{
				string title = Plain(MenuHeader.Of(item.Header));

				if (item.Items.Count > 0)
				{
					Assert.IsNull(item.Icon, $"{engine.Name}: the submenu {title} shows an icon.");

					continue;
				}

				Assert.IsTrue(byPlace.TryGetValue((menu, title), out string? id), $"{engine.Name}: {menu}/{title} is no command of the catalog.");
				AssertShows(engine.Name + " menu bar", id!, item);
				checkedItems++;
			}

			Assert.IsTrue(checkedItems > 50, engine.Name + ": the menu bar has many items: " + checkedItems);
		}
	});

	[TestMethod]
	public void TheContextMenusOfTheTabTheExplorerAndTheEditor_ShowTheIconsOfTheTable() => WpfTestHost.RunAsync(async () =>
	{
		foreach (var engine in MenuEngines)
		{
			await using StudioHarness studio = await StartAsync(engine);

			var documents = studio.Services.GetRequiredService<DocumentSession>();
			var editors = studio.Services.GetRequiredService<EditorContextMenus>();
			var view = DocumentSession.GetView(documents.Layout.ActiveTab)!;

			foreach ((string name, IReadOnlyList<string?> ids, Func<IReadOnlyList<ContextMenuEntry>> entries) in new (string, IReadOnlyList<string?>, Func<IReadOnlyList<ContextMenuEntry>>)[]
			{
				("tab menu", [.. TabCommands.ContextMenuCommandIds], static () => TabCommands.ContextMenu),
				("explorer menu", [.. ExplorerCommands.CommandIds], static () => ExplorerCommands.ContextMenu),
				("editor menu", editors.CommandIdsOf(view), () => editors.EntriesOf(view))
			})
			{
				ContextMenu menu = Open(studio, entries);

				try
				{
					MenuItem[] items = [.. menu.Items.OfType<MenuItem>()];
					string[] commands = [.. ids.OfType<string>()];

					Assert.AreEqual(commands.Length, items.Length, $"{engine.Name} {name}: an item for each command.");

					for (int i = 0; i < commands.Length; i++)
						AssertShows($"{engine.Name} {name}", commands[i], items[i]);
				}
				finally
				{
					menu.IsOpen = false;
				}
			}
		}
	});

	[TestMethod]
	public void TheTabMenu_HasAnIconForEveryCommandThatHasAGlyph_AndOnlyTheThreeCloseRulesAreBare()
	{
		string[] bare = [.. TabCommands.ContextMenuCommandIds.Where(static id => StudioCommandIcons.Of(id) is null)];

		CollectionAssert.AreEquivalent(new[] { StudioCommandIds.TabCloseOthers, StudioCommandIds.TabCloseToTheRight, StudioCommandIds.TabCloseSaved }, bare);
	}
}
