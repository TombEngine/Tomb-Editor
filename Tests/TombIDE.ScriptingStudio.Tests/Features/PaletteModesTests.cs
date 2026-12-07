using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.Controllers.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Controllers.WorkspaceSymbols;
using Nickelony.CodeKit.LanguageFeatures.WorkspaceSymbols;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.QuickPick;
using Nickelony.Toolkit.QuickPick.Files;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Palette;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombIDE.ScriptingStudio.Languages;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Palette;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The palette modes of the studio (plan T47d, phase 7): the files, the symbols, the line, the workspace symbols, the open editors and the Script Catalog, each under its
/// row of the table of prefixes.
/// </summary>
[TestClass]
public class PaletteModesTests
{
	private const string ScriptText = "[Language]\r\nFile= 0,English.txt\r\n\r\n[Options]\r\nFlipEffects=ENABLED\r\n\r\n[Level]\r\nLegend= Hello\r\n";

	private static Task<StudioHarness> StartAsync()
		=> StudioHarness.StartAsync(
			seed: static studio =>
			{
				_ = Directory.CreateDirectory(Path.Combine(studio.Root, "Engine"));
				_ = Directory.CreateDirectory(Path.Combine(studio.Root, ".tide", "state"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), ScriptText);
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), "[Strings]\r\nA\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "photo.png"), "not a script");
			},
			configure: static services =>
			{
				services.AddSingleton(TestProfiles.CatalogOf(TestProfiles.IrisScriptAndLua));
				services.AddSingleton<IReferenceDescriptionRenderer>(new TextRenderer());
			});

	private sealed class TextRenderer : IReferenceDescriptionRenderer
	{
		public UIElement Render(string text)
			=> new TextBlock { Text = text };
	}

	private static async Task<IReadOnlyList<QuickPickItem>> ItemsAsync(IQuickPickProvider provider, string query = "")
		=> await provider.GetItemsAsync(new QuickPickRequest(query, []), CancellationToken.None);

	[TestMethod]
	public void EveryModeOfTheTable_HasAProvider_ExceptTheListOfModesWhichTheLibraryOwns() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var palette = studio.Provider.GetRequiredService<PaletteHost>();

		foreach (PaletteMode mode in PaletteModes.All)
			Assert.IsTrue(palette.IsAvailable(mode), mode.Name);

		CollectionAssert.AreEquivalent(PaletteModes.All.ToArray(), palette.Modes.ToArray());

		// The commands of the modes are no longer dimmed: Ctrl+P and the others reach the palette.
		var commands = studio.Provider.GetRequiredService<CommandHost>();

		foreach (PaletteMode mode in PaletteModes.All.Where(static mode => !mode.IsReserved))
			Assert.IsTrue(commands.CanRun(mode.CommandId), mode.CommandId);

		await Task.CompletedTask;
	});

	[TestMethod]
	public void TheProvidersOfTheLibraries_ReportThePrefixesOfTheTable_SoADriftIsNoticed() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var identity = studio.Services.GetRequiredService<DocumentIdentityPolicy>();

		Assert.AreEqual(PaletteModes.DocumentSymbols.Prefix, new DocumentSymbolQuickPickProvider(() => null, new DocumentSymbolQuickPickOptions { GroupByKind = false }, null).Prefix);
		Assert.AreEqual(PaletteModes.DocumentSymbolsByKind.Prefix, new DocumentSymbolQuickPickProvider(() => null, new DocumentSymbolQuickPickOptions { GroupByKind = true }, null).Prefix);
		Assert.AreEqual(PaletteModes.Line.Prefix, new GoToLineQuickPickProvider(() => null, GoToLineQuickPickOptions.Default).Prefix);
		Assert.AreEqual(PaletteModes.WorkspaceSymbols.Prefix, new WorkspaceSymbolQuickPickProvider(() => [], static (_, _) => Task.CompletedTask, identity, WorkspaceSymbolQuickPickOptions.Default, null).Prefix);
		Assert.AreEqual(PaletteModes.OpenEditors.Prefix, new OpenEditorsQuickPickProvider(static () => [], static _ => { }, identity, OpenEditorsQuickPickOptions.Default).Prefix);
		Assert.AreEqual(PaletteModes.Files.Prefix, studio.Services.GetRequiredService<StudioPaletteModes>().Files!.Prefix);
		Assert.AreEqual(PaletteModes.ScriptCatalog.Prefix, new ScriptCatalogQuickPickProvider(studio.Services.GetRequiredService<ScriptCatalogViewModel>(), studio.Services.GetRequiredService<ReferenceDescriptionService>(), studio.Services.GetRequiredService<TombLib.WPF.Services.Abstract.ILocalizationService>()).Prefix);
	});

	[TestMethod]
	public void TheFilesMode_ListsTheFilesTheExplorerListsAndNoOther_NeverTheStateFolder() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		// The script folder is below the project, so a file of the state folder of the project does not lie in a root at all; put one in the script folder too.
		Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, ".tide"));
		File.WriteAllText(Path.Combine(studio.ScriptFolder, ".tide", "state.json"), "{}");

		IQuickPickProvider files = studio.Services.GetRequiredService<StudioPaletteModes>().Files!;
		string[] labels = [];

		for (int attempt = 0; attempt < 50 && !labels.Contains("Script.txt"); attempt++)
		{
			labels = [.. (await ItemsAsync(files)).Select(static item => item.Label)];

			if (!labels.Contains("Script.txt"))
				await Task.Delay(100);
		}

		CollectionAssert.Contains(labels, "Script.txt");
		CollectionAssert.Contains(labels, "English.txt");
		CollectionAssert.DoesNotContain(labels, "state.json", "The state folder of the project is never offered.");
		CollectionAssert.DoesNotContain(labels, "photo.png", "A file that the explorer hides (no language owns it) is not offered either.");
	});

	[TestMethod]
	public void AFileWithALineAndAColumn_OpensThereCountedFromOne() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var modes = studio.Services.GetRequiredService<StudioPaletteModes>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.ScriptFolder, "Script.txt");

		await modes.OpenFileAsync(new FileOpenRequest(path, new LineColumnQuery(4, 3)), CancellationToken.None);

		var editor = documents.ActiveView!.Editor;

		Assert.AreEqual(4, editor.Document.GetLineByOffset(editor.CaretOffset).LineNumber);
		Assert.AreEqual(3, editor.CaretOffset - editor.Document.GetLineByOffset(editor.CaretOffset).Offset + 1);
	});

	[TestMethod]
	public void AFileWithANegativeLine_OpensThereCountedFromTheEnd() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var modes = studio.Services.GetRequiredService<StudioPaletteModes>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.ScriptFolder, "Script.txt");

		await modes.OpenFileAsync(new FileOpenRequest(path, new LineColumnQuery(-2, null)), CancellationToken.None);

		var editor = documents.ActiveView!.Editor;

		Assert.AreEqual(editor.Document.LineCount - 1, editor.Document.GetLineByOffset(editor.CaretOffset).LineNumber, "-2 is the line before the last one.");
	});

	[TestMethod]
	public void AClosedFileWithATrailingNewline_CountsItsLastLineFromTheEnd_AsTheEditorDoes() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var modes = studio.Services.GetRequiredService<StudioPaletteModes>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.ScriptFolder, "Tail.txt");

		File.WriteAllText(path, "one\r\ntwo\r\nthree\r\n");

		await modes.OpenFileAsync(new FileOpenRequest(path, new LineColumnQuery(-1, 99)), CancellationToken.None);

		var editor = documents.ActiveView!.Editor;

		// The editor shows the empty line after the last terminator, and that is the last line: a count of the lines of the file on disk would stop one line short.
		Assert.AreEqual(4, editor.Document.LineCount);
		Assert.AreEqual(4, editor.Document.GetLineByOffset(editor.CaretOffset).LineNumber);
		Assert.AreEqual(editor.Document.TextLength, editor.CaretOffset, "A column past the end of the line stays on the line.");
	});

	[TestMethod]
	public void TheOpenEditorsMode_ListsTheOpenTabsWithTheirNames() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var modes = studio.Services.GetRequiredService<StudioPaletteModes>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		_ = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "English.txt"));

		string[] titles = [.. modes.ListOpenTabs().Select(static tab => tab.Title)];

		CollectionAssert.Contains(titles, "Script.txt");
		CollectionAssert.Contains(titles, "English.txt");
	});

	[TestMethod]
	public void AIrisScriptWorkspace_GetsItsSymbolsFromTheOutline_WithPositions_AndAnOpenEditorWinsOverTheDisk() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var modes = studio.Services.GetRequiredService<StudioPaletteModes>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		IWorkspaceSymbolProvider provider = modes.GetWorkspaceProviders().Single(candidate => candidate is OutlineWorkspaceSymbolProvider);
		IReadOnlyList<WorkspaceSymbol> symbols = await provider.GetWorkspaceSymbolsAsync(new WorkspaceSymbolRequest(string.Empty), CancellationToken.None);
		WorkspaceSymbol options = symbols.First(static symbol => symbol.Name.Contains("Options", StringComparison.OrdinalIgnoreCase));

		Assert.AreEqual("Script.txt", Path.GetFileName(options.Location.DocumentUri.LocalPath));
		Assert.AreEqual(3, options.Location.Range!.Value.Start.Line, "The [Options] section is on the fourth line (zero-based 3).");

		// The query narrows by name.
		IReadOnlyList<WorkspaceSymbol> narrowed = await provider.GetWorkspaceSymbolsAsync(new WorkspaceSymbolRequest("level"), CancellationToken.None);

		Assert.IsTrue(narrowed.Count >= 1 && narrowed.All(static symbol => symbol.Name.Contains("level", StringComparison.OrdinalIgnoreCase)));

		// An unsaved edit in the open editor is what the symbols show.
		var view = documents.ActiveView!;

		view.Editor.Document.Insert(0, "[Extra]\r\n");

		IReadOnlyList<WorkspaceSymbol> edited = await provider.GetWorkspaceSymbolsAsync(new WorkspaceSymbolRequest("extra"), CancellationToken.None);

		Assert.IsTrue(edited.Count >= 1, "The symbols are read from the text of the editor.");
	});

	[TestMethod]
	public void TheScriptCatalogMode_ListsEveryRow_AndPickingOneShowsItsDescriptionBesideTheCode() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var catalog = studio.Services.GetRequiredService<ScriptCatalogViewModel>();
		var descriptions = studio.Services.GetRequiredService<ReferenceDescriptionService>();
		var group = studio.Services.GetRequiredService<ReferenceGroupService>();
		var provider = new ScriptCatalogQuickPickProvider(catalog, descriptions, studio.Services.GetRequiredService<TombLib.WPF.Services.Abstract.ILocalizationService>());

		IReadOnlyList<QuickPickItem> items = await ItemsAsync(provider);

		Assert.IsTrue(catalog.IsLoaded, "The mode loads the catalogs when it is first asked.");
		Assert.AreEqual(catalog.Categories.Sum(static category => category.Rows.Count), items.Count);
		Assert.AreEqual(items.Count, items.Select(static item => item.Key).Distinct().Count(), "Every item has its own key.");

		QuickPickItem pick = items.First(static item => item.Description is not null && item.Label.Contains('_', StringComparison.Ordinal));

		await provider.AcceptAsync(new QuickPickAcceptRequest(pick, "%" + pick.Label), CancellationToken.None);

		Assert.IsNotNull(group.ReferenceGroup);
		Assert.AreEqual(1, group.ReferenceGroup.Tabs.Count);
		Assert.AreEqual(pick.Label, ((ReferenceTabContent)group.ReferenceGroup.Tabs[0].Tag!).Title);
	});

	[TestMethod]
	public void EachPrefix_OpensItsMode() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var palette = studio.Provider.GetRequiredService<PaletteHost>();

		foreach (PaletteMode mode in PaletteModes.All.Where(static mode => !mode.IsReserved))
		{
			Assert.IsTrue(palette.Open(mode), mode.Name);
			Assert.IsTrue(palette.IsOpen, mode.Name);

			palette.Dismiss();
		}
	});
}
