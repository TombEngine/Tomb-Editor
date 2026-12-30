using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Lsp.Provider;
using Nickelony.Toolkit.LocalPaths;
using System.Reflection;
using System.Text.Json;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Lua.Server;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Tests;

[TestClass]
public class LuaLanguageTests
{
	private string _root = string.Empty;

	[TestInitialize]
	public void CreateRoot()
	{
		_root = Path.Combine(Path.GetTempPath(), "LuaLanguageTests-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_root);
	}

	[TestCleanup]
	public void DeleteRoot()
		=> Directory.Delete(_root, recursive: true);

	private static JsonElement Parse(string json)
		=> JsonSerializer.Deserialize<JsonElement>(json);

	private LanguageBindingContext CreateContext(IScriptResourceLocator? locator = null)
	{
		var binding = new LanguageBinding(LuaIds.Language, ".", ["**/*.lua"], []);
		var profile = new ScriptEngineProfile(new("ten"), [binding], [], [], [], null);
		var workspace = new ScriptWorkspace(_root, _root, _root, profile, locator ?? new ScriptResourceLocator(_root));

		return LanguageBindingContext.Create(workspace, binding, new LuaOptions(), Mock.Of<IDocumentSnapshotSource>(), NullLogger.Instance);
	}

	[TestMethod]
	public void Identity_IsLuaWithItsGrammarInTheConfigsArea()
	{
		var language = new LuaLanguage();

		Assert.AreEqual(new ScriptLanguageId("lua"), language.Id);
		Assert.AreEqual("Lua", language.DisplayName);
		Assert.AreEqual(ScriptResourceArea.Configs, language.Assets.Grammar.Area);
		Assert.AreEqual("source.lua", language.Assets.GrammarScopeName);
		Assert.AreEqual(0, language.CustomEditors.Count);
	}

	[TestMethod]
	public void ParseOptions_NullOrEmptyObject_ReturnsTheOptions()
	{
		Assert.IsTrue(new LuaLanguage().ParseOptions(null).Succeeded);
		Assert.IsTrue(new LuaLanguage().ParseOptions(Parse("{}")).Succeeded);
	}

	[TestMethod]
	public void ParseOptions_AnyOption_IsAnIssueThatPointsToTheLuarcFile()
	{
		ScriptLanguageOptionsResult result = new LuaLanguage().ParseOptions(Parse("""{ "libraryFolders": [".API"] }"""));

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual("libraryFolders", result.Issues.Single().OptionName);
		StringAssert.Contains(result.Issues.Single().Message, ".luarc.json");
	}

	[TestMethod]
	public void ParseOptions_NotAnObject_ReportsTheRoot()
		=> Assert.AreEqual("(root)", new LuaLanguage().ParseOptions(Parse("[]")).Issues.Single().OptionName);

	[TestMethod]
	public async Task CreateFeatures_HandsTheProviderOfTheBindingToEverySlotThatTakesOne()
	{
		using var provider = new RecordingProvider();
		LanguageBindingContext? seen = null;
		var language = new LuaLanguage(context =>
		{
			seen = context;
			return provider;
		});
		LanguageBindingContext context = CreateContext();

		await using ILanguageFeatureSet set = language.CreateFeatures(context);

		Assert.AreSame(context, seen);

		PropertyInfo[] slots = [.. typeof(LanguageFeatures).GetProperties(BindingFlags.Public | BindingFlags.Instance)];

		Assert.AreEqual(38, slots.Length);

		foreach (PropertyInfo slot in slots)
		{
			object? value = slot.GetValue(set.Features);

			// A language server publishes its diagnostics, so the slots that answer a request for them are the ones that it does not fill.
			if (slot.Name is nameof(LanguageFeatures.Diagnostics) or nameof(LanguageFeatures.ProjectCheck))
				Assert.IsNull(value, slot.Name);
			else
				Assert.AreSame(provider, value, slot.Name);
		}
	}

	[TestMethod]
	public async Task WorkspaceDiagnostics_OfAFileThatIsNotOpen_Arrive()
	{
		using var provider = new RecordingProvider();
		await using ILanguageFeatureSet set = new LuaLanguage(_ => provider).CreateFeatures(CreateContext());
		var received = new List<WorkspaceDiagnosticsChangedEventArgs>();
		IWorkspaceDiagnosticsSource source = set.Features.WorkspaceDiagnostics!;
		var unopened = DocumentUri.FromLocalPath(Path.Combine(_root, "Levels", "unopened.lua"));
		var diagnostic = new WorkspaceDiagnostic(DiagnosticSeverity.Warning, "Undefined global 'foo'.", new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 3)));

		source.WorkspaceDiagnosticsChanged += (_, args) => received.Add(args);
		provider.RaiseWorkspaceDiagnosticsUpdated(unopened, [diagnostic]);

		Assert.AreEqual(1, received.Count);
		Assert.AreEqual(unopened, received[0].DocumentUri);
		Assert.AreEqual("Undefined global 'foo'.", received[0].Diagnostics.Single().Message);
	}

	[TestMethod]
	public async Task DisposingTheFeatureSet_DisposesTheProviderOnce()
	{
		using var provider = new RecordingProvider();
		ILanguageFeatureSet set = new LuaLanguage(_ => provider).CreateFeatures(CreateContext());

		await set.DisposeAsync();
		await set.DisposeAsync();

		Assert.AreEqual(1, provider.DisposeAsyncCalls);
	}

	[TestMethod]
	public void ProviderOptions_ReportTheDiagnosticsOfFilesThatAreNotOpen()
		=> Assert.IsTrue(LuaServerSetup.CreateProviderOptions().ReportWorkspaceDiagnostics);

	[TestMethod]
	public void GetExecutablePath_IsNullUntilTheBundledServerExists()
	{
		var locator = new ScriptResourceLocator(_root);

		Assert.IsNull(LuaServerSetup.GetExecutablePath(locator));

		string executable = locator.GetPath(ScriptResourceArea.Tide, "LuaLS", "bin", "lua-language-server.exe");

		Directory.CreateDirectory(Path.GetDirectoryName(executable)!);
		File.WriteAllText(executable, string.Empty);

		Assert.AreEqual(executable, LuaServerSetup.GetExecutablePath(locator));
	}

	[TestMethod]
	public async Task CreateFeatures_WithTheRealProviderAndNoServer_CreatesAndDisposesWithoutBlocking()
	{
		await using ILanguageFeatureSet set = new LuaLanguage().CreateFeatures(CreateContext());

		Assert.IsInstanceOfType(set.Features.Completion, typeof(LanguageServerFeatureProvider));
		Assert.AreSame(set.Features.Completion, set.Features.WorkspaceDiagnostics);
		Assert.IsFalse(((ILanguageServerFeatureProvider)set.Features.Completion!).IsAvailable);
	}

	// Answers every request with nothing and counts disposals.
	private sealed class RecordingProvider : FakeLanguageServerFeatureProvider
	{
		public int DisposeAsyncCalls { get; private set; }

		public override ValueTask DisposeAsync()
		{
			DisposeAsyncCalls++;

			return ValueTask.CompletedTask;
		}
	}
}
