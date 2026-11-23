using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using Nickelony.Toolkit.LocalPaths;
using System.Windows;
using System.Windows.Controls;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.ClassicScript.Building;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Lua;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Tests.ClassicScript.Building;
using TombLib.Scripting.TRX;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// A window to try the editor host by hand: one tab for each of the four languages, each with a sample script, the real language
/// object and its features. It opens only when <c>TOMBLIB_SCRIPTING_HARNESS=1</c> is set, and the test ends when the window is closed,
/// so it never runs with the rest. Lua shows what the language gives without a language server (highlighting and the editing
/// behaviours), because the server is not part of the test output.
/// </summary>
[TestClass]
public class ScriptEditorHarness
{
	private const string Switch = "TOMBLIB_SCRIPTING_HARNESS";

	private static readonly ScriptResourceLocator s_resources = new(AppContext.BaseDirectory);

	[TestMethod]
	public void ShowTheFourLanguages_UntilTheWindowIsClosed() => WpfTest.Run(async () =>
	{
		if (Environment.GetEnvironmentVariable(Switch) != "1")
			Assert.Inconclusive($"The harness window is opened by hand: set {Switch}=1 and run this test.");

		using NgProjectFixture project = new();

		project.WriteScript(ClassicScriptSample);

		ClassicScriptLanguage classicScript = new(new ClassicScriptLanguageHost(UiDispatcher.FromCurrent(), () => new Dictionary<string, string>()));
		GameFlowLanguage gameFlow = new();
		TrxLanguage trx = new();
		LuaLanguage lua = new();

		await using ILanguageFeatureSet classicScriptFeatures = classicScript.CreateFeatures(CreateContext(classicScript, project.CreateWorkspace(), new ClassicScriptOptions(), "*.txt"));
		await using ILanguageFeatureSet gameFlowFeatures = gameFlow.CreateFeatures(CreateContext(gameFlow, CreateWorkspace(gameFlow, @"C:\Project\Script", "*.txt"), new GameFlowOptions(), "*.txt"));
		await using ILanguageFeatureSet trxFeatures = trx.CreateFeatures(CreateContext(trx, CreateWorkspace(trx, @"C:\Project\data", "*.json5"), new TrxOptions(new Version(4, 8)), "*.json5"));
		await using ILanguageFeatureSet luaFeatures = lua.CreateFeatures(CreateContext(lua, CreateWorkspace(lua, @"C:\Project\Scripts", "**/*.lua"), new LuaOptions(), "**/*.lua"));

		TabControl tabs = new();

		tabs.Items.Add(CreateTab("ClassicScript (TRNG)", classicScript, DocumentUri.FromLocalPath(project.ScriptPath), classicScriptFeatures.Features, ClassicScriptSample));
		tabs.Items.Add(CreateTab("GameFlow", gameFlow, DocumentUri.FromLocalPath(@"C:\Project\Script\Script.txt"), gameFlowFeatures.Features, GameFlowSample));
		tabs.Items.Add(CreateTab("TRX", trx, DocumentUri.FromLocalPath(@"C:\Project\data\gameflow.json5"), trxFeatures.Features, TrxSample));
		tabs.Items.Add(CreateTab("Lua", lua, DocumentUri.FromLocalPath(@"C:\Project\Scripts\Levels\test.lua"), luaFeatures.Features, LuaSample));

		TaskCompletionSource closed = new();
		Window window = new() { Title = "ScriptEditorView harness", Width = 1000, Height = 700, Content = tabs };

		window.Closed += (_, _) => closed.TrySetResult();
		window.Show();

		await closed.Task;

		foreach (TabItem tab in tabs.Items)
			((IDisposable)tab.Content).Dispose();
	}, TimeSpan.FromHours(2));

	private static TabItem CreateTab(string header, IScriptLanguage language, DocumentUri uri, LanguageFeatures features, string text)
	{
		ScriptEditorView view = new($"{header} harness", language, s_resources);

		view.Editor.Text = text;
		view.Attach(uri, features);

		return new TabItem { Header = header, Content = view };
	}

	private static ScriptWorkspace CreateWorkspace(IScriptLanguage language, string scripts, string glob)
	{
		LanguageBinding binding = new(language.Id, ".", [glob], []);
		ScriptEngineProfile profile = new(new("harness"), [binding], [], [], [], null);

		return new ScriptWorkspace(@"C:\Project", scripts, @"C:\Project", profile, s_resources);
	}

	private static LanguageBindingContext CreateContext(IScriptLanguage language, ScriptWorkspace workspace, object options, string glob)
		=> LanguageBindingContext.Create(workspace, new LanguageBinding(language.Id, ".", [glob], []), options, Mock.Of<IDocumentSnapshotSource>(), NullLogger.Instance);

	private const string ClassicScriptSample = "[Language]\r\nFile= 0,English.txt\r\n\r\n[Title]\r\nLevel= data\\title,0\r\nLoadCamera= 0,0,0,0,0,0,0\r\n\r\n"
		+ "[Level]\r\nName= First Level\r\nLevel= data\\first,1\r\nHorizon= ENABLED\r\nLoadCamera= 0,0,0,0,0,0,0\r\n";

	private const string GameFlowSample = "OPTIONS:\r\n\tCYPHER_CODE: 5\r\n\tNO_SUCH_THING: 5\r\nEND:\r\n\r\nLEVEL: Caves\r\n\tGAME: data/caves.tr2\r\n\tTRACK: 4\r\nEND:\r\n";

	private const string TrxSample = "{\n\t\"title\": \"Caves\",\n\t\"file\": \"level1\",\n\t\"levels\": [\n\t\t{ \"name\": \"x\" }\n\t]\n}\n";

	private const string LuaSample = "local unused = 1\r\nfunction greet(name)\r\n\treturn name\r\nend\r\n";
}
