using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Building;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Tests.Languages;
using TombLib.LevelData;
using TombLib.Scripting.Building;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

/// <summary>
/// What a studio tells its host beside the pages: that it has started, that the menu of an editor opens, that the script was built, and the lines of the Problems list.
/// </summary>
[TestClass]
public class StudioAccessTests
{
	[TestMethod]
	public void AStudioTellsThatItHasStarted_AndThatItsScriptWasBuilt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(show: false);

		string folder = Path.Combine(studio.Root, "Second", "Script");

		_ = Directory.CreateDirectory(folder);
		File.WriteAllText(Path.Combine(folder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");

		await using IScriptingStudioHost host = studio.Provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource
		{
			ProjectRoot = Path.Combine(studio.Root, "Second"),
			ScriptFolder = folder,
			EngineFolder = Path.Combine(studio.Root, "Engine"),
			GameVersion = TRVersion.Game.TR4,
			MainScriptFile = Path.Combine(folder, "Script.txt"),
			DefaultLanguageFile = Path.Combine(folder, "English.txt")
		});
		int started = 0;
		List<StudioScriptBuiltEventArgs> built = [];

		host.Started += (_, _) => started++;
		host.ScriptBuilt += (_, e) => built.Add(e);

		Assert.IsFalse(host.HasStarted);
		Assert.IsTrue(await host.StartAndWaitAsync());
		await WpfTestHost.WaitUntilAsync(() => started == 1, "the start is told");
		Assert.IsTrue(host.HasStarted);
		Assert.AreEqual("Script.txt", Path.GetFileName((await host.Scripts.GetFilesAsync()).Single().Path));

		ScriptBuildReport report = await host.BuildScriptAsync();

		Assert.AreEqual(1, built.Count);
		Assert.AreEqual(report.Outcome, built[0].Report.Outcome);
		Assert.IsFalse(built[0].IsAfterSave);

		await host.StopAsync();
		Assert.IsFalse(host.HasStarted);
		Assert.IsFalse(await host.StartAndWaitAsync());
	});

	[TestMethod]
	public void TheMenuOfAnEditorTakesEntriesOfTheHost_EachTimeItOpens() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		ScriptEditorView view = DocumentSession.GetView(await studio.Services.GetRequiredService<DocumentSession>().OpenAsync(Path.Combine(studio.ScriptFolder, "Script.txt"), editorId: TextStudioEditor.Id))!;
		ContextMenu menu = view.Editor.ContextMenu;

		studio.Services.GetRequiredService<EditorContextMenus>().Opening += (_, e) =>
		{
			Assert.AreSame(menu, e.Menu);
			_ = e.Menu.Items.Add(new MenuItem { Header = "Count the words" });
		};

		for (int time = 0; time < 2; time++)
		{
			menu.IsOpen = true;
			await WpfTestHost.WaitUntilAsync(() => menu.Items.Count > 2, "the menu has its entries");
			Assert.AreEqual("Count the words", (menu.Items[^1] as MenuItem)?.Header);
			Assert.AreEqual(1, menu.Items.OfType<MenuItem>().Count(static item => item.Header is "Count the words"));
			menu.IsOpen = false;
		}
	});

	[TestMethod]
	public void TheHostReadsTheProblems_AndKeepsLinesOfItsOwn() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var problems = studio.Services.GetRequiredService<StudioProblems>();
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");
		var line = new ScriptProblem(script, new TextPositionRange(new(1, 0), new(1, 4)), DiagnosticSeverity.Warning, "A name is too long.", "Names");
		var general = new ScriptProblem(null, null, DiagnosticSeverity.Information, "Ten names were checked.", "Names");
		int changes = 0;

		problems.Changed += (_, _) => changes++;
		problems.Set("Names", [line, general]);
		Assert.AreEqual(1, changes);

		StudioProblemList list = await problems.ReadAsync();

		Assert.IsTrue(list.IsComplete);
		CollectionAssert.AreEquivalent(new[] { line, general }, list.Problems.Where(static problem => problem.Source == "Names").ToArray());

		// Another source keeps its lines.
		problems.Set("Spelling", [line]);
		problems.Set("Names", []);

		list = await problems.ReadAsync();
		Assert.IsFalse(list.Problems.Any(static problem => problem.Source == "Names"));
		Assert.IsTrue(list.Problems.Any(static problem => problem.Source == "Spelling"));
	});

	[TestMethod]
	public void TheHostWaitsForTheLanguagesAsLongAsItWants_AndHearsWhatIsNotChecked() => WpfTestHost.RunAsync(async () =>
	{
		var source = new SlowDiagnostics();
		var module = new FakeLanguageModule("irisScript", features: () => new LanguageFeatures { DiagnosticsSource = source });

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => LanguageModuleTests.ServeModules(services, TestProfiles.IrisScriptAndLua, module));

		var problems = studio.Services.GetRequiredService<StudioProblems>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");

		ScriptEditorView view = DocumentSession.GetView(await documents.OpenAsync(script))!;

		view.Editor.Document.Insert(0, "; typed\r\n");

		StudioProblemList now = await problems.ReadAsync(TimeSpan.Zero);

		Assert.IsFalse(now.IsComplete);
		CollectionAssert.AreEqual(new[] { script }, now.Unchecked.ToArray());

		Task<StudioProblemList> waiting = problems.ReadAsync(TimeSpan.FromMinutes(1));

		source.Version = long.MaxValue;

		StudioProblemList later = await waiting;

		Assert.IsTrue(later.IsComplete);
		Assert.AreEqual(0, later.Unchecked.Count);

		// A language that does not say what it has checked is only known to be done when the list has been quiet.
		source.Version = null;
		now = await problems.ReadAsync(TimeSpan.Zero);
		Assert.AreEqual((false, 0), (now.IsComplete, now.Unchecked.Count));
		Assert.IsTrue((await problems.ReadAsync()).IsComplete);
	});

	private sealed class SlowDiagnostics : IDiagnosticsSource
	{
		public event EventHandler<DiagnosticsChangedEventArgs>? DiagnosticsChanged
		{
			add { }
			remove { }
		}

		public long? Version { get; set; } = 0;

		public DiagnosticsSnapshot GetDiagnostics(DocumentUri documentUri)
			=> new([], Version);
	}
}
