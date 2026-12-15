using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Tests.Parity;

/// <summary>
/// The access keys of the menus (phase 10 part C, owner decision): Alt and a letter open a top-level menu (File, Edit, View and so on), and the common items have a letter of their own.
/// The letters of the menu bar are strings of the string table, the letters of the items are the table of the catalog (<see cref="StudioAccessKeys"/>).
/// </summary>
[TestClass]
public class MenuAccessKeyTests
{
	private static readonly (string Name, TRVersion.Game Game, string MainScript, bool HasLanguageFile)[] s_engines =
	[
		("TR4", TRVersion.Game.TR4, "Script.txt", true),
		("TRNG", TRVersion.Game.TRNG, "Script.txt", true),
		("TR2", TRVersion.Game.TR2, "Script.txt", true),
		("TR1X", TRVersion.Game.TR1X, "gameflow.json5", false),
		("TombEngine", TRVersion.Game.TombEngine, "Gameflow.lua", false)
	];

	private static Task<StudioHarness> StartAsync((string Name, TRVersion.Game Game, string MainScript, bool HasLanguageFile) engine)
		=> StudioHarness.StartAsync(
			seed: studio => File.WriteAllText(Path.Combine(studio.ScriptFolder, engine.MainScript), engine.MainScript.EndsWith(".lua", StringComparison.Ordinal) ? "-- gameflow\n" : "[Language]\r\n"),
			gameVersion: engine.Game,
			mainScriptName: engine.MainScript,
			hasLanguageFile: engine.HasLanguageFile);

	private static IEnumerable<(string Path, MenuItem Item)> AllItems(IEnumerable<MenuItem> items, string parent)
	{
		foreach (MenuItem item in items)
		{
			string path = parent.Length == 0 ? MenuHeader.Of(item.Header) : parent + "/" + MenuHeader.Of(item.Header);

			yield return (path, item);

			foreach ((string, MenuItem) inner in AllItems(item.Items.OfType<MenuItem>(), path))
				yield return inner;
		}
	}

	[TestMethod]
	public void TheTopLevelMenus_HaveAUniqueAccessKey_OnEveryEngine() => WpfTestHost.RunAsync(async () =>
	{
		foreach (var engine in s_engines)
		{
			await using StudioHarness studio = await StartAsync(engine);

			MenuItem[] menus = [.. studio.View.Menu.Items.OfType<MenuItem>()];
			string[] names = [.. menus.Select(static menu => MenuHeader.Of(menu.Header))];

			CollectionAssert.AreEqual(new[] { "File", "Edit", "Selection", "View", "Go", "Build", "Help" }, names, engine.Name);

			char[] keys = [.. menus.Select(static menu => MenuHeader.KeyOf(menu.Header) ?? '?')];

			CollectionAssert.AreEqual(new[] { 'F', 'E', 'S', 'V', 'G', 'B', 'H' }, keys, engine.Name + ": " + string.Join(", ", menus.Select(static menu => menu.Header)));
			Assert.AreEqual(keys.Length, keys.Select(char.ToUpperInvariant).Distinct().Count(), engine.Name + ": two menus share an access key.");

			foreach (MenuItem menu in menus)
				StringAssert.Contains(MenuHeader.Of(menu.Header), MenuHeader.KeyOf(menu.Header)!.Value.ToString(), "The letter is one of the title: " + menu.Header, StringComparison.OrdinalIgnoreCase);
		}
	});

	[TestMethod]
	public void TheItemsOfEveryMenu_HaveDistinctAccessKeys_ThatAreLettersOfTheirTitles() => WpfTestHost.RunAsync(async () =>
	{
		int marked = 0;

		foreach (var engine in s_engines)
		{
			await using StudioHarness studio = await StartAsync(engine);

			foreach (IGrouping<string, (string Path, MenuItem Item)> menu in AllItems(studio.View.Menu.Items.OfType<MenuItem>(), string.Empty).GroupBy(static entry => entry.Path.Contains('/', StringComparison.Ordinal) ? entry.Path[..entry.Path.LastIndexOf('/')] : string.Empty))
			{
				if (menu.Key.Length == 0)
					continue;

				char[] keys = [.. menu.Select(static entry => MenuHeader.KeyOf(entry.Item.Header)).OfType<char>()];

				Assert.AreEqual(keys.Length, keys.Select(char.ToUpperInvariant).Distinct().Count(), $"{engine.Name} {menu.Key}: two items share an access key: {string.Join(", ", keys)}");
				marked += keys.Length;

				foreach ((string path, MenuItem item) in menu.Where(static entry => MenuHeader.KeyOf(entry.Item.Header) is not null))
					StringAssert.Contains(MenuHeader.Of(item.Header), MenuHeader.KeyOf(item.Header)!.Value.ToString(), $"{path}: the letter is one of the title.", StringComparison.OrdinalIgnoreCase);
			}
		}

		Assert.IsTrue(marked > 100, "The common items have keys: " + marked);
	});

	[TestMethod]
	public void EveryCommandOfTheCatalog_IsInTheMenuTableOrInTheListOfTheOnesThatAreInNoMenuOnPurpose_AndNeverInBoth() => WpfTestHost.RunAsync(async () =>
	{
		var problems = new List<string>();

		foreach (var engine in s_engines)
		{
			await using StudioHarness studio = await StartAsync(engine);

			foreach (CommandDescriptor descriptor in studio.Provider.GetRequiredService<CommandHost>().Catalog.Descriptors)
			{
				bool placed = StudioMenuTable.Layout.Find(descriptor.Id) is not null;
				bool unplaced = StudioMenuTable.IsUnplaced(descriptor.Id);

				if (placed == unplaced)
					problems.Add($"{engine.Name}: {descriptor.Id} is {(placed ? "in the table and in Unplaced" : "in neither the table nor Unplaced")}");
			}
		}

		Assert.AreEqual(0, problems.Distinct().Count(), string.Join(Environment.NewLine, problems.Distinct()));
	});

	[TestMethod]
	public void TheEntriesOfTheEditorContextMenu_HaveDistinctAccessKeys_OnEveryEngine() => WpfTestHost.RunAsync(async () =>
	{
		foreach (var engine in s_engines)
		{
			await using StudioHarness studio = await StartAsync(engine);

			var documents = studio.Services.GetRequiredService<DocumentSession>();
			var menus = studio.Services.GetRequiredService<EditorContextMenus>();
			var host = studio.Provider.GetRequiredService<CommandHost>();
			var view = DocumentSession.GetView(documents.Layout.ActiveTab)!;

			// What the menu shows is what the language supports; the entries that are hidden take no letter.
			string[] ids = [.. menus.CommandIdsOf(view).OfType<string>().Where(host.Runner.IsSupported)];
			(string Id, char Key)[] keys = [.. ids.Select(id => (Id: id, Key: host.Catalog.Descriptors.Single(descriptor => descriptor.Id == id).AccessKey)).Where(static item => item.Key is not null).Select(static item => (item.Id, item.Key!.Value))];
			string clash = string.Join(", ", keys.GroupBy(static item => char.ToUpperInvariant(item.Key)).Where(static group => group.Count() > 1).Select(static group => $"{group.Key}: {string.Join(" and ", group.Select(static item => item.Id))}"));

			Assert.IsTrue(keys.Length >= 5, engine.Name + ": the entries have keys.");
			Assert.AreEqual(string.Empty, clash, $"{engine.Name}: two entries of the context menu share an access key.");
		}
	});

	[TestMethod]
	public void EveryKeyOfTheTable_BelongsToACommandOfTheCatalog_AndTheHostGivesItToTheCommand() => WpfTestHost.RunAsync(async () =>
	{
		var seen = new HashSet<string>(StringComparer.Ordinal);

		foreach (var engine in s_engines)
		{
			await using StudioHarness studio = await StartAsync(engine);

			var host = studio.Provider.GetRequiredService<CommandHost>();

			foreach (CommandDescriptor descriptor in host.Catalog.Descriptors)
			{
				if (!StudioAccessKeys.All.TryGetValue(descriptor.Id, out char key))
				{
					Assert.IsNull(descriptor.AccessKey, descriptor.Id + " has a key that the table does not know.");

					continue;
				}

				_ = seen.Add(descriptor.Id);

				Assert.AreEqual(key, descriptor.AccessKey, descriptor.Id + ": the host gives the command the key of the table.");
				Assert.IsNotNull(descriptor.MenuPlacement, descriptor.Id + " has a key and is in no menu.");
			}
		}

		string[] missing = [.. StudioAccessKeys.All.Keys.Where(id => !seen.Contains(id))];

		Assert.AreEqual(0, missing.Length, "Keys of commands that no engine has: " + string.Join(", ", missing));
	});

	[TestMethod]
	public void TheMenuBarOfTheDarkUiStyle_ShowsEachHeaderAsAnAccessText_SoTheLetterIsUnderlinedAndTheKeyIsThere() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(s_engines[1]);

		studio.Show();
		WpfTestHost.Flush();

		var texts = new List<string>();

		void Walk(DependencyObject node)
		{
			if (node is AccessText accessText)
				texts.Add(accessText.Text);

			for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(node); i++)
				Walk(System.Windows.Media.VisualTreeHelper.GetChild(node, i));
		}

		Walk(studio.View.Menu);

		// A header that the template shows as plain text would show the underscore itself. The activation by Alt and the letter is the work of WPF on a window that is active, and is
		// checked in the real executable (decision log of phase 10 part C), where the window is hosted in a WinForms form.
		CollectionAssert.AreEqual(new[] { "_File", "_Edit", "_Selection", "_View", "_Go", "_Build", "_Help" }, texts, "Each top-level header is an access text with its mark.");
	});

	[TestMethod]
	public void TheAltKeysOfTheMenuBar_ClashWithNoKeyOfTheStudio_ThatAltAndALetterAlone() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(s_engines[1]);

		var keys = await studio.Services.GetRequiredService<TombLib.Workbench.Keys.WorkbenchKeyBindingsFactory>().GetAsync();
		string[] menuLetters = ["F", "E", "S", "V", "G", "B", "H"];

		foreach (CommandDescriptor descriptor in studio.Provider.GetRequiredService<CommandHost>().Catalog.Descriptors)
		{
			string text = keys.GetDisplayText(descriptor.Id);

			foreach (string chord in text.Split(" / ", StringSplitOptions.RemoveEmptyEntries).SelectMany(static part => part.Split(", ", StringSplitOptions.RemoveEmptyEntries)))
				Assert.IsFalse(menuLetters.Any(letter => chord == "Alt+" + letter), $"{descriptor.Id} is bound to {chord}, which opens a menu.");
		}
	});
}
