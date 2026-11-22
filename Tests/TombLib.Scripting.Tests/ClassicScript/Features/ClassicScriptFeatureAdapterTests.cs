using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nickelony.CodeKit.LanguageFeatures.DocumentLinks;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.Folding;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.LanguageFeatures.Synchronization;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.ClassicScript.Features;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Tests.ClassicScript.Building;

namespace TombLib.Scripting.Tests.ClassicScript.Features;

// The language service has its own tests; these hold the adapters of the application: the mapping of its results to the CodeKit
// providers, the parse that the features share, the project files and the overlay.
[TestClass]
public class ClassicScriptFeatureAdapterTests
{
	private const string Script =
		"[Language]\r\nFile= 0,English.txt\r\n\r\n"
		+ "#INCLUDE \"levels.txt\"\r\n#INCLUDE \"missing.txt\"\r\n\r\n"
		+ "; first note\r\n; second note\r\n"
		+ "[Options]\r\nLoadSave= ENABLED\r\n\r\n"
		+ "#DEFINE MY_FLAG 5\r\n"
		+ "[Level]\r\nName= First Level\r\nLevel= data\\first,1\r\nSnow= SNOW_ALL_OUTSIDE\r\nNoSuchCommand= 1\r\n";

	private const string Include = "[Level]\r\nName= Second Level\r\nLevel= data\\second,2\r\n";

	private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

	private sealed class Harness : IDisposable
	{
		private readonly DedicatedThreadDispatcher _dispatcher = new("ClassicScriptFeatureAdapterTests");

		public Harness(ClassicScriptDialect dialect = ClassicScriptDialect.Trng, string? pluginScript = null, bool withHost = true)
		{
			Project = new NgProjectFixture();
			Project.WriteScript(Script);
			Project.WriteScriptFile("levels.txt", Include);

			string? pluginsFolder = null;

			if (pluginScript is not null)
			{
				pluginsFolder = Path.Combine(Project.Root, "Plugins");

				Directory.CreateDirectory(pluginsFolder);
				File.WriteAllText(Path.Combine(pluginsFolder, "Plugin_Demo.script"), pluginScript);
			}

			Buffers = [];

			var binding = new LanguageBinding(ClassicScriptIds.Language, ".", ["*.txt"], []);
			var profile = new ScriptEngineProfile(new("trng"), [binding], [], [], [], null);
			var workspace = new ScriptWorkspace(Project.Root, Project.ScriptFolder, Project.EngineFolder, profile, new ScriptResourceLocator(AppContext.BaseDirectory))
			{
				PluginsFolder = pluginsFolder
			};

			LanguageBindingContext context = LanguageBindingContext.Create(workspace, binding, new ClassicScriptOptions(dialect), Mock.Of<IDocumentSnapshotSource>(), NullLogger.Instance);
			ClassicScriptLanguageHost? host = withHost ? new ClassicScriptLanguageHost(_dispatcher, () => new Dictionary<string, string>(Buffers)) : null;

			// The feature set is created on the thread of the application, as its diagnostics source requires.
			Set = _dispatcher.Invoke(() => new ClassicScriptLanguage(host).CreateFeatures(context));
		}

		public NgProjectFixture Project { get; }

		public Dictionary<string, string> Buffers { get; }

		public ILanguageFeatureSet Set { get; }

		public LanguageFeatures Features => Set.Features;

		public string ScriptPath => Project.ScriptPath;

		public string IncludePath => Path.Combine(Project.ScriptFolder, "levels.txt");

		public string LanguagePath => Path.Combine(Project.ScriptFolder, "English.txt");

		public static DocumentUri Uri(string path) => DocumentUri.FromLocalPath(path);

		public async Task<IReadOnlyList<SemanticToken>> WaitForTokensAsync(string path, string text, Func<IReadOnlyList<SemanticToken>, bool>? accept = null)
		{
			DocumentUri uri = Uri(path);
			var published = new TaskCompletionSource<IReadOnlyList<SemanticToken>>(TaskCreationOptions.RunContinuationsAsynchronously);

			void OnUpdated(object? sender, SemanticTokensUpdatedEventArgs e)
			{
				if (e.DocumentUri == uri && (accept?.Invoke(e.SemanticTokens) ?? true))
					published.TrySetResult(e.SemanticTokens);
			}

			Features.SemanticTokens!.SemanticTokensUpdated += OnUpdated;

			try
			{
				Features.DocumentSynchronization!.UpdateDocument(uri, text, 1);

				return await published.Task.WaitAsync(s_timeout);
			}
			finally
			{
				Features.SemanticTokens.SemanticTokensUpdated -= OnUpdated;
			}
		}

		public void Dispose()
		{
			Set.DisposeAsync().AsTask().GetAwaiter().GetResult();
			_dispatcher.Dispose();
			Project.Dispose();
		}
	}

	private static string TextOf(SemanticToken token, string text)
		=> token.Range.GetText(text);

	[TestMethod]
	public void CreateFeatures_FillsTheAdapterSlots_ForBothDialects()
	{
		foreach (ClassicScriptDialect dialect in new[] { ClassicScriptDialect.Trng, ClassicScriptDialect.Tr4 })
		{
			using var harness = new Harness(dialect, withHost: false);

			Assert.IsNotNull(harness.Features.Folding);
			Assert.IsNotNull(harness.Features.DocumentSymbols);
			Assert.IsNotNull(harness.Features.DocumentLinks);
			Assert.IsNotNull(harness.Features.SemanticTokens);
			Assert.AreSame(harness.Features.SemanticTokens, harness.Features.DocumentSynchronization);
		}
	}

	[TestMethod]
	public async Task Folding_FoldsSectionsCommentRunsAndIncludeRuns()
	{
		using var harness = new Harness();

		IReadOnlyList<FoldingRange> ranges = (await harness.Features.Folding!.GetFoldingRangesAsync(new FoldingRangeRequest(Harness.Uri(harness.ScriptPath), Script)))!;

		// Lines are 0-based: [Language] 0..4, the includes 3..4, the comment run 6..7, [Options] 8..11, [Level] 12..16.
		Assert.IsTrue(ranges.Any(range => range.StartLine == 3 && range.EndLine == 4 && range.Kind == FoldingRangeKind.Imports));
		Assert.IsTrue(ranges.Any(range => range.StartLine == 6 && range.EndLine == 7 && range.Kind == FoldingRangeKind.Comment));
		Assert.IsTrue(ranges.Any(range => range.StartLine == 0 && range.EndLine == 4 && range.Kind == FoldingRangeKind.Region));
		Assert.IsTrue(ranges.Any(range => range.StartLine == 12 && range.EndLine == 16 && range.Kind == FoldingRangeKind.Region));
		Assert.IsTrue(ranges.All(range => range.EndLine > range.StartLine));
	}

	[TestMethod]
	public async Task Folding_Tr4Dialect_FoldsNoRunOfIncludes()
	{
		using var harness = new Harness(ClassicScriptDialect.Tr4, withHost: false);

		IReadOnlyList<FoldingRange> ranges = (await harness.Features.Folding!.GetFoldingRangesAsync(new FoldingRangeRequest(Harness.Uri(harness.ScriptPath), Script)))!;

		Assert.IsFalse(ranges.Any(range => range.Kind == FoldingRangeKind.Imports));
		Assert.IsTrue(ranges.Any(range => range.Kind == FoldingRangeKind.Comment));
	}

	[TestMethod]
	public async Task Folding_FileThatIsNotPartOfTheProject_HasNoRanges()
	{
		using var harness = new Harness();
		string stranger = Path.Combine(harness.Project.ScriptFolder, "stranger.txt");

		File.WriteAllText(stranger, Script);

		Assert.IsNull(await harness.Features.Folding!.GetFoldingRangesAsync(new FoldingRangeRequest(Harness.Uri(stranger), Script)));
	}

	[TestMethod]
	public async Task Symbols_ListSectionsWithTheirIncludesAndDefines()
	{
		using var harness = new Harness();

		IReadOnlyList<DocumentSymbol> symbols = await harness.Features.DocumentSymbols!.GetDocumentSymbolsAsync(new DocumentSymbolRequest(Harness.Uri(harness.ScriptPath), Script, string.Empty));

		DocumentSymbol language = symbols.First(symbol => symbol.Name == "[Language]");
		DocumentSymbol level = symbols.First(symbol => symbol.Kind == DocumentSymbolKind.Module);

		Assert.AreEqual(DocumentSymbolKind.Section, language.Kind);
		Assert.AreEqual("First Level", level.Name);
		Assert.IsTrue(language.Children.Any(child => child.Kind == DocumentSymbolKind.File));
		Assert.IsTrue(symbols.SelectMany(symbol => symbol.Children).Any(child => child.Kind == DocumentSymbolKind.Constant && child.Name == "MY_FLAG"));
		Assert.AreEqual("[Language]", language.SelectionRange!.Value.GetText(Script));
	}

	[TestMethod]
	public async Task Symbols_FilterKeepsTheNamesThatContainTheText()
	{
		using var harness = new Harness();

		IReadOnlyList<DocumentSymbol> symbols = await harness.Features.DocumentSymbols!.GetDocumentSymbolsAsync(new DocumentSymbolRequest(Harness.Uri(harness.ScriptPath), Script, "first level"));

		Assert.AreEqual(1, symbols.Count);
		Assert.AreEqual("First Level", symbols[0].Name);
	}

	[TestMethod]
	public async Task Symbols_Tr4Dialect_ListTheSectionsAlone()
	{
		using var harness = new Harness(ClassicScriptDialect.Tr4, withHost: false);

		IReadOnlyList<DocumentSymbol> symbols = await harness.Features.DocumentSymbols!.GetDocumentSymbolsAsync(new DocumentSymbolRequest(Harness.Uri(harness.ScriptPath), Script, string.Empty));

		Assert.IsTrue(symbols.All(symbol => symbol.Kind != DocumentSymbolKind.File && symbol.Kind != DocumentSymbolKind.Constant));
		Assert.IsTrue(symbols.SelectMany(symbol => symbol.Children).All(child => child.Kind != DocumentSymbolKind.File));
	}

	[TestMethod]
	public async Task OutlineGroups_ArrangeTheSymbolsInTheFourRootGroups()
	{
		using var harness = new Harness();

		IReadOnlyList<DocumentSymbol> symbols = await harness.Features.DocumentSymbols!.GetDocumentSymbolsAsync(new DocumentSymbolRequest(Harness.Uri(harness.ScriptPath), Script, string.Empty));
		IReadOnlyList<ClassicScriptOutlineGroup> groups = ClassicScriptOutlineGroups.Group(symbols);

		CollectionAssert.AreEqual(
			new[] { ClassicScriptOutlineGroupKind.Sections, ClassicScriptOutlineGroupKind.Levels, ClassicScriptOutlineGroupKind.Includes, ClassicScriptOutlineGroupKind.Defines },
			groups.Select(group => group.Kind).ToArray());
		CollectionAssert.AreEqual(new[] { "[Language]", "[Options]" }, groups[0].Symbols.Take(2).Select(symbol => symbol.Name).ToArray());
		Assert.AreEqual("First Level", groups[1].Symbols.Single().Name);
		Assert.AreEqual(2, groups[2].Symbols.Count);
		Assert.AreEqual("MY_FLAG", groups[3].Symbols.Single().Name);
		Assert.IsTrue(groups.SelectMany(group => group.Symbols).All(symbol => symbol.Children.Count == 0));
		Assert.AreEqual("Outline.Includes", groups[2].NameKey);
	}

	[TestMethod]
	public void OutlineGroups_EmptyGroupsAreLeftOut()
		=> Assert.AreEqual(0, ClassicScriptOutlineGroups.Group([]).Count);

	[TestMethod]
	public async Task Links_PointAtTheFileOfEachInclude_AndMarkAMissingOne()
	{
		using var harness = new Harness();

		IReadOnlyList<DocumentLink> links = (await harness.Features.DocumentLinks!.GetDocumentLinksAsync(new DocumentLinkRequest(Harness.Uri(harness.ScriptPath), Script)))!;

		Assert.AreEqual(2, links.Count);
		Assert.AreEqual("levels.txt", links[0].Range.GetText(Script));
		Assert.AreEqual(harness.IncludePath, links[0].Target!.LocalPath, ignoreCase: true);
		Assert.AreEqual(harness.IncludePath, links[0].Tooltip, ignoreCase: true);
		Assert.AreEqual(Path.Combine(harness.Project.ScriptFolder, "missing.txt"), links[1].Target!.LocalPath, ignoreCase: true);
		StringAssert.EndsWith(links[1].Tooltip, "(file not found)");
	}

	[TestMethod]
	public async Task Links_AnUnsavedBufferCountsAsAnExistingFile()
	{
		using var harness = new Harness();

		harness.Buffers[Path.Combine(harness.Project.ScriptFolder, "missing.txt")] = Include;

		IReadOnlyList<DocumentLink> links = (await harness.Features.DocumentLinks!.GetDocumentLinksAsync(new DocumentLinkRequest(Harness.Uri(harness.ScriptPath), Script)))!;

		Assert.IsFalse(links[1].Tooltip!.EndsWith("(file not found)", StringComparison.Ordinal));
	}

	[TestMethod]
	public async Task Links_Tr4Dialect_HasNone()
	{
		using var harness = new Harness(ClassicScriptDialect.Tr4, withHost: false);

		IReadOnlyList<DocumentLink> links = (await harness.Features.DocumentLinks!.GetDocumentLinksAsync(new DocumentLinkRequest(Harness.Uri(harness.ScriptPath), Script)))!;

		Assert.AreEqual(0, links.Count);
	}

	[TestMethod]
	public async Task SemanticTokens_NameTheMeaningOfEachWord()
	{
		using var harness = new Harness();

		IReadOnlyList<SemanticToken> tokens = await harness.WaitForTokensAsync(harness.ScriptPath, Script);
		Dictionary<string, string> types = tokens.GroupBy(token => TextOf(token, Script)).ToDictionary(group => group.Key, group => group.First().Type);

		Assert.AreEqual("section", types["[Options]"]);
		Assert.AreEqual("directive", types["#INCLUDE"]);
		Assert.AreEqual("classicCommand", types["LoadSave"]);
		Assert.AreEqual("ngCommand", types["Snow"]);
		Assert.AreEqual("constant", types["SNOW_ALL_OUTSIDE"]);
		Assert.AreEqual("unknownCommand", types["NoSuchCommand"]);
		Assert.AreEqual("define", types["MY_FLAG"]);
		Assert.IsTrue(tokens.All(token => token.Type is not ("number" or "string")));
		Assert.IsTrue(tokens.First(token => TextOf(token, Script) == "MY_FLAG").HasModifier("declaration"));
	}

	[TestMethod]
	public async Task SemanticTokens_APluginConstantOfTheProject_IsAPluginConstant()
	{
		using var harness = new Harness(pluginScript: "<START_CONSTANTS>\r\nPLUGIN_DEMO_FLAG:$40\r\n<END>\r\n");
		string text = "[Level]\r\nName= A\r\nSnow= PLUGIN_DEMO_FLAG\r\n";

		harness.Project.WriteScript(text);

		IReadOnlyList<SemanticToken> tokens = await harness.WaitForTokensAsync(harness.ScriptPath, text);

		Assert.AreEqual("pluginConstant", tokens.First(token => TextOf(token, text) == "PLUGIN_DEMO_FLAG").Type);
	}

	[TestMethod]
	public async Task SemanticTokens_Tr4Dialect_MarksAnNgCommandAsNotInTheDialect()
	{
		using var harness = new Harness(ClassicScriptDialect.Tr4, withHost: false);

		IReadOnlyList<SemanticToken> tokens = await harness.WaitForTokensAsync(harness.ScriptPath, Script);
		SemanticToken snow = tokens.First(token => TextOf(token, Script) == "Snow");
		SemanticToken loadSave = tokens.First(token => TextOf(token, Script) == "LoadSave");

		Assert.IsTrue(snow.HasModifier(ClassicScriptSemanticTokenScopes.NotInDialectModifier));
		Assert.IsFalse(loadSave.HasModifier(ClassicScriptSemanticTokenScopes.NotInDialectModifier));
		Assert.AreEqual("invalid.deprecated.classicscript", ClassicScriptSemanticTokenScopes.GetScope(snow.Type, snow.Modifiers));
	}

	[TestMethod]
	public async Task SemanticTokens_AnIncludeFile_IsReadAsAProjectFile()
	{
		using var harness = new Harness();

		IReadOnlyList<SemanticToken> tokens = await harness.WaitForTokensAsync(harness.IncludePath, Include);

		Assert.AreEqual("section", tokens.First(token => TextOf(token, Include) == "[Level]").Type);
		Assert.AreEqual("classicCommand", tokens.First(token => TextOf(token, Include) == "Name").Type);
	}

	[TestMethod]
	public async Task SemanticTokens_ALanguageFile_IsReadAsALanguageFile()
	{
		using var harness = new Harness();
		const string text = "[Strings]\r\nFirst Level\r\n; note\r\n";

		IReadOnlyList<SemanticToken> tokens = await harness.WaitForTokensAsync(harness.LanguagePath, text);

		Assert.AreEqual("section", tokens.First(token => TextOf(token, text) == "[Strings]").Type);
	}

	[TestMethod]
	public async Task SemanticTokens_FileThatIsNotPartOfTheProject_HasNone()
	{
		using var harness = new Harness();
		string stranger = Path.Combine(harness.Project.ScriptFolder, "stranger.txt");

		File.WriteAllText(stranger, Script);

		IReadOnlyList<SemanticToken> tokens = await harness.WaitForTokensAsync(stranger, Script);

		Assert.AreEqual(0, tokens.Count);
	}

	[TestMethod]
	public async Task SemanticTokens_AnIncludeAddedByAnEdit_MakesTheNewFileAProjectFile()
	{
		using var harness = new Harness();
		string newPath = Path.Combine(harness.Project.ScriptFolder, "extra.txt");

		File.WriteAllText(newPath, Include);

		// The first read of the project files happens now; the file is not part of the project yet.
		Assert.AreEqual(0, (await harness.WaitForTokensAsync(newPath, Include)).Count);

		string edited = Script + "#INCLUDE \"extra.txt\"\r\n";

		// The edit is unsaved: the host reports it as an open buffer, which the project files are read through.
		harness.Buffers[harness.ScriptPath] = edited;

		await harness.WaitForTokensAsync(harness.ScriptPath, edited);

		Assert.IsTrue((await harness.WaitForTokensAsync(newPath, Include)).Count > 0);
	}

	[TestMethod]
	public async Task SemanticTokens_OnlyTheNewestReportOfADocumentPublishes()
	{
		using var harness = new Harness();
		DocumentUri uri = Harness.Uri(harness.ScriptPath);
		var versions = new List<long?>();
		var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		harness.Features.SemanticTokens!.SemanticTokensUpdated += (_, e) =>
		{
			lock (versions)
				versions.Add(e.Version);

			if (e.Version == 50)
				done.TrySetResult();
		};

		for (int version = 1; version <= 50; version++)
			harness.Features.DocumentSynchronization!.UpdateDocument(uri, Script + new string(' ', version), version);

		await done.Task.WaitAsync(s_timeout);

		lock (versions)
			Assert.AreEqual(50, versions[^1]);

		Assert.AreEqual(50, harness.Features.SemanticTokens.GetSemanticTokens(uri).Version);
	}

	[TestMethod]
	public async Task SemanticTokens_ClosingADocument_ForgetsItsTokens()
	{
		using var harness = new Harness();

		await harness.WaitForTokensAsync(harness.ScriptPath, Script);

		harness.Features.DocumentSynchronization!.CloseDocument(Harness.Uri(harness.ScriptPath));

		Assert.AreEqual(0, harness.Features.SemanticTokens!.GetSemanticTokens(Harness.Uri(harness.ScriptPath)).Tokens.Count);
	}

	[TestMethod]
	public void SemanticTokenScopes_CoverEveryTypeOfTheLegend()
	{
		var noModifiers = new List<string>();

		foreach (string type in TRNGScriptCompiler.LanguageService.ClassicScriptSemanticTokenLegend.TokenTypes)
		{
			string? scope = ClassicScriptSemanticTokenScopes.GetScope(type, noModifiers);

			if (type is "number" or "string")
				Assert.IsNull(scope, type);
			else
				StringAssert.EndsWith(scope, ClassicScriptSemanticTokenScopes.LanguageSuffix, type);
		}

		Assert.AreEqual("entity.name.tag.section.classicscript", ClassicScriptSemanticTokenScopes.GetScope("section", noModifiers));
		Assert.AreEqual("support.function.command.classicscript", ClassicScriptSemanticTokenScopes.GetScope("classicCommand", noModifiers));
		Assert.AreEqual("entity.other.attribute-name.command.classicscript", ClassicScriptSemanticTokenScopes.GetScope("ngCommand", noModifiers));
		Assert.AreEqual("constant.language.mnemonic.classicscript", ClassicScriptSemanticTokenScopes.GetScope("pluginConstant", noModifiers));
		Assert.AreEqual("keyword.control.directive.classicscript", ClassicScriptSemanticTokenScopes.GetScope("directive", noModifiers));
		Assert.IsNull(ClassicScriptSemanticTokenScopes.GetScope("notALegendType", noModifiers));
	}

	[TestMethod]
	public void SemanticTokenTypes_FollowTheOrderOfTheLegend()
	{
		string[] names = [.. Enum.GetNames<TRNGScriptCompiler.LanguageService.ClassicScriptTokenType>()];

		Assert.AreEqual(names.Length, TRNGScriptCompiler.LanguageService.ClassicScriptSemanticTokenLegend.TokenTypes.Count);

		for (int i = 0; i < names.Length; i++)
		{
			string legend = TRNGScriptCompiler.LanguageService.ClassicScriptSemanticTokenLegend.TokenTypes[i];

			// The enum member Text is the legend's string.
			Assert.IsTrue(names[i].Equals(legend, StringComparison.OrdinalIgnoreCase) || (names[i] == "Text" && legend == "string"), $"{names[i]} / {legend}");
		}
	}
}
