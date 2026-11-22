using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nickelony.CodeKit.LanguageFeatures.Formatting;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.LocalPaths;
using System.Text.Json;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.ClassicScript.Building;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Tests.ClassicScript.Building;
using TombLib.Scripting.Tests.Editing;

namespace TombLib.Scripting.Tests.ClassicScript;

[TestClass]
public class ClassicScriptLanguageTests
{
	private static JsonElement Parse(string json)
		=> JsonSerializer.Deserialize<JsonElement>(json);

	private static LanguageBindingContext CreateContext(NgProjectFixture project, object? options, string? pluginsFolder = null)
	{
		var binding = new LanguageBinding(ClassicScriptIds.Language, ".", ["*.txt"], []);
		var profile = new ScriptEngineProfile(new("trng"), [binding], [], [], [], null);
		var workspace = new ScriptWorkspace(project.Root, project.ScriptFolder, project.EngineFolder, profile, new ScriptResourceLocator(AppContext.BaseDirectory))
		{
			PluginsFolder = pluginsFolder
		};

		return LanguageBindingContext.Create(workspace, binding, options, Mock.Of<IDocumentSnapshotSource>(), NullLogger.Instance);
	}

	[TestMethod]
	public void Identity_IsClassicScriptWithItsAssetsInTheConfigsArea()
	{
		var language = new ClassicScriptLanguage();

		Assert.AreEqual(new ScriptLanguageId("classicScript"), language.Id);
		Assert.AreEqual("ClassicScript", language.DisplayName);
		Assert.AreEqual(ScriptResourceArea.Configs, language.Assets.LanguageConfiguration.Area);
		Assert.AreEqual(ScriptResourceArea.Configs, language.Assets.Grammar.Area);
		Assert.AreEqual("source.classicscript", language.Assets.GrammarScopeName);
	}

	[TestMethod]
	public void ParseOptions_Null_ReturnsTheDefaults()
	{
		ScriptLanguageOptionsResult result = new ClassicScriptLanguage().ParseOptions(null);

		Assert.IsTrue(result.Succeeded);
		Assert.AreEqual(new ClassicScriptOptions(), result.Options);
	}

	[TestMethod]
	public void ParseOptions_AllOptions_AreTyped()
	{
		ScriptLanguageOptionsResult result = new ClassicScriptLanguage().ParseOptions(
			Parse("""{ "dialect": "tr4", "constantsFile": "my_constants.txt", "mainLanguage": "French" }"""));

		Assert.IsTrue(result.Succeeded);
		Assert.AreEqual(new ClassicScriptOptions(ClassicScriptDialect.Tr4, "my_constants.txt", "French"), result.Options);
	}

	[TestMethod]
	public void ParseOptions_TrngDialect_IsAccepted()
	{
		ScriptLanguageOptionsResult result = new ClassicScriptLanguage().ParseOptions(Parse("""{ "dialect": "trng" }"""));

		Assert.AreEqual(ClassicScriptDialect.Trng, ((ClassicScriptOptions)result.Options!).Dialect);
	}

	[TestMethod]
	[DataRow("""{ "dialect": "tr5" }""", "dialect")]
	[DataRow("""{ "dialect": 4 }""", "dialect")]
	[DataRow("""{ "constantsFile": "" }""", "constantsFile")]
	[DataRow("""{ "mainLanguage": 3 }""", "mainLanguage")]
	[DataRow("""{ "dialect": "TR4" }""", "dialect")]
	[DataRow("""{ "tabSize": 4 }""", "tabSize")]
	public void ParseOptions_InvalidOption_ReportsAnIssueForThatOption(string json, string optionName)
	{
		ScriptLanguageOptionsResult result = new ClassicScriptLanguage().ParseOptions(Parse(json));

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual(optionName, result.Issues.Single().OptionName);
	}

	[TestMethod]
	public void ParseOptions_SeveralProblems_ReportsAllOfThem()
	{
		ScriptLanguageOptionsResult result = new ClassicScriptLanguage().ParseOptions(Parse("""{ "dialect": "x", "constantsFile": "", "other": 1 }"""));

		CollectionAssert.AreEquivalent(new[] { "dialect", "constantsFile", "other" }, result.Issues.Select(issue => issue.OptionName).ToArray());
	}

	[TestMethod]
	public void ParseOptions_NotAnObject_ReportsTheRoot()
		=> Assert.AreEqual("(root)", new ClassicScriptLanguage().ParseOptions(Parse("[1]")).Issues.Single().OptionName);

	[TestMethod]
	public void CustomEditors_StringTableIsTheDefaultEditorOfLanguageFiles()
	{
		CustomEditorContribution editor = new ClassicScriptLanguage().CustomEditors.Single();

		Assert.AreEqual(ClassicScriptLanguage.StringTableEditorId, editor.EditorId);
		Assert.IsTrue(editor.IsDefault);
		Assert.IsTrue(editor.RequiresContent);
	}

	[TestMethod]
	[DataRow("English.txt", "[Strings]\r\nA\r\n")]
	[DataRow("English.txt", "; comment\r\n[PSXStrings]\r\nA\r\n")]
	[DataRow("English.txt", "[PCStrings]\r\nA\r\n")]
	[DataRow("french.TXT", "[ExtraNG]\r\n0: A\r\n")]
	public void CustomEditors_LanguageFile_IsMatched(string fileName, string text)
		=> Assert.IsTrue(new ClassicScriptLanguage().CustomEditors.Single().Matches(fileName, new StringTextSnapshot(text), LocalPathComparisonPolicy.CaseInsensitive));

	[TestMethod]
	[DataRow("script.txt", "[Options]\r\nPlugin= 0, A, IGNORE\r\n")]
	[DataRow("script.txt", "[Level]\r\nName=A\r\n")]
	[DataRow("notes.txt", "free text")]
	[DataRow("English.json", "[Strings]\r\nA\r\n")]
	public void CustomEditors_OtherFile_IsNotMatched(string fileName, string text)
		=> Assert.IsFalse(new ClassicScriptLanguage().CustomEditors.Single().Matches(fileName, new StringTextSnapshot(text), LocalPathComparisonPolicy.CaseInsensitive));

	[TestMethod]
	public void CustomEditors_NeedsTheTextOfTheFile()
		=> Assert.IsFalse(new ClassicScriptLanguage().CustomEditors.Single().Matches("English.txt"));

	[TestMethod]
	public async Task CreateFeatures_Tr4_HasTheTombLibProvidersAndNoNgSource()
	{
		using var project = new NgProjectFixture();
		var options = new ClassicScriptOptions(ClassicScriptDialect.Tr4);

		await using ILanguageFeatureSet set = new ClassicScriptLanguage().CreateFeatures(CreateContext(project, options));

		LanguageFeatures features = set.Features;

		Assert.IsNotNull(features.Completion);
		Assert.IsNotNull(features.Hover);
		Assert.IsNotNull(features.SignatureHelp);
		Assert.IsNotNull(features.Definitions);
		Assert.IsNotNull(features.Formatting);
		Assert.IsNotNull(features.Diagnostics);
		Assert.IsNull(features.DiagnosticsSource);
		Assert.IsNull(features.WorkspaceDiagnostics);
	}

	[TestMethod]
	public async Task CreateFeatures_TrngWithoutHost_HasNoDiagnosticsAtAll()
	{
		using var project = new NgProjectFixture();

		await using ILanguageFeatureSet set = new ClassicScriptLanguage().CreateFeatures(CreateContext(project, new ClassicScriptOptions()));

		Assert.IsNotNull(set.Features.Completion);
		Assert.IsNull(set.Features.Diagnostics);
		Assert.IsNull(set.Features.DiagnosticsSource);
	}

	[TestMethod]
	public async Task CreateFeatures_TrngWithHost_OwnsTheNgScripterDiagnosticsSource()
	{
		using var project = new NgProjectFixture();
		using var dispatcher = new DedicatedThreadDispatcher("ClassicScriptLanguageTests");
		var language = new ClassicScriptLanguage(new ClassicScriptLanguageHost(dispatcher, () => new Dictionary<string, string>()));

		ILanguageFeatureSet set = dispatcher.Invoke(() => language.CreateFeatures(CreateContext(project, new ClassicScriptOptions())));

		Assert.IsInstanceOfType(set.Features.DiagnosticsSource, typeof(NgScripterDiagnosticsSource));
		Assert.AreSame(set.Features.DiagnosticsSource, set.Features.WorkspaceDiagnostics);
		Assert.IsNull(set.Features.Diagnostics);

		var source = (NgScripterDiagnosticsSource)set.Features.DiagnosticsSource!;

		await dispatcher.InvokeAsync(() => source.HandleProjectChanged());
		await set.DisposeAsync();

		await set.DisposeAsync();
	}

	[TestMethod]
	public async Task CreateFeatures_LeavesTheStageAAdapterSlotsEmpty()
	{
		using var project = new NgProjectFixture();

		await using ILanguageFeatureSet set = new ClassicScriptLanguage().CreateFeatures(CreateContext(project, new ClassicScriptOptions(ClassicScriptDialect.Tr4)));

		// TODO(phase 2, T48 stage A adapters): these slots are filled by the adapters over the language service.
		Assert.IsNull(set.Features.Folding);
		Assert.IsNull(set.Features.DocumentSymbols);
		Assert.IsNull(set.Features.DocumentLinks);
		Assert.IsNull(set.Features.SemanticTokens);
	}

	[TestMethod]
	public async Task CreateFeatures_FormattingSlot_FormatsThroughTheProvider()
	{
		using var project = new NgProjectFixture();
		await using ILanguageFeatureSet set = new ClassicScriptLanguage().CreateFeatures(CreateContext(project, new ClassicScriptOptions(ClassicScriptDialect.Tr4)));
		DocumentUri uri = DocumentUri.FromLocalPath(project.ScriptPath);

		const string text = "Name=A  \r\n";
		string result = WorkspaceEditText.Apply(text, await set.Features.Formatting!.GetFormattingEditsAsync(new FormattingRequest(uri, text, FormattingOptions.Default)));

		Assert.AreEqual("Name= A\r\n", result);
	}

	[TestMethod]
	public void CreateContext_CarriesThePluginsFolderOfTheWorkspace()
	{
		using var project = new NgProjectFixture();

		Assert.AreEqual(@"D:\Plugins", CreateContext(project, null, @"D:\Plugins").PluginsFolder);
		Assert.IsNull(CreateContext(project, null).PluginsFolder);
	}

	[TestMethod]
	public void NgScripterOptionsBuilder_BindingContext_UsesTheBindingRootAndThePluginsFolder()
	{
		using var project = new NgProjectFixture();
		string plugins = Path.Combine(project.Root, "Plugins");

		TRNGScriptCompiler.TRNGCompilerOptions options = NgScripterOptionsBuilder.Create(CreateContext(project, null, plugins));

		Assert.AreEqual(project.EngineFolder, options.EngineDirectory);
		Assert.AreEqual(project.ScriptFolder, options.ScriptDirectory);
		Assert.AreEqual(plugins, options.PluginDirectory);
		Assert.AreEqual(Path.Combine(AppContext.BaseDirectory, "scripter_constants.txt"), options.ConstantsFilePath);
	}
}
