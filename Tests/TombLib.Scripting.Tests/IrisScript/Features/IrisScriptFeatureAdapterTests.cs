using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nickelony.CodeKit.LanguageFeatures.DocumentLinks;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.Folding;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.LanguageFeatures.Synchronization;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.IrisScript.Building;
using TombLib.Scripting.IrisScript.Features;
using TombLib.Scripting.IrisScript.Navigation;
using TombLib.Scripting.IrisScript.ReferenceData;
using TombLib.Scripting.IrisScript.Types;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Tests.IrisScript.Building;
using NgDialect = IrisScript.IrisScriptDialect;

namespace TombLib.Scripting.Tests.IrisScript.Features;

// The language service has its own tests; these hold the adapters of the application: the mapping of its results to the CodeKit
// providers, the parse that the features share, the project files and the overlay.
[TestClass]
public class IrisScriptFeatureAdapterTests
{
	private const string Script =
		"[Language]\r\nFile= 0,English.txt\r\n\r\n"
		+ "#INCLUDE \"levels.txt\"\r\n#INCLUDE \"missing.txt\"\r\n\r\n"
		+ "; first note\r\n; second note\r\n"
		+ "[Options]\r\nLoadSave= ENABLED\r\n\r\n"
		+ "#DEFINE MY_FLAG 5\r\n"
		+ "[Level]\r\nName= First Level\r\nLevel= data\\first,1\r\nSnow= SNOW_ALL_OUTSIDE\r\nNoSuchCommand= 1\r\n";

	private const string Include = "[Level]\r\nName= Second Level\r\nLevel= data\\second,2\r\n";

	// A file without a section: read as a script, its lines are unknown commands; read as a language file, they are text.
	private const string FrenchText = "; note\r\nHello world\r\nSecond = line\r\nName= x\r\n";

	private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

	// A project context whose parse waits at the gate, so a test closes or disposes while a compute is under way.
	private sealed class GatedContext : IrisScriptProjectContext
	{
		public GatedContext(NgProjectFixture project)
			: base(NgDialect.Trng, () => NgScripterOptionsBuilder.Create(project.CreateWorkspace()), new IrisScriptOpenBuffers())
		{ }

		public ManualResetEventSlim Entered { get; } = new();

		public ManualResetEventSlim Release { get; } = new();

		public ManualResetEventSlim Returned { get; } = new();

		public override IrisScriptParsedDocument? GetDocument(DocumentUri documentUri, string text)
		{
			Entered.Set();
			Release.Wait(s_timeout);

			try
			{
				return base.GetDocument(documentUri, text);
			}
			finally
			{
				Returned.Set();
			}
		}
	}

	private sealed class Harness : IDisposable
	{
		private readonly DedicatedThreadDispatcher _dispatcher = new("IrisScriptFeatureAdapterTests");

		public Harness(IrisScriptDialect dialect = IrisScriptDialect.Trng, string? pluginScript = null, bool withHost = true, IrisScriptLabels? labels = null)
		{
			Project = new NgProjectFixture();
			Project.WriteScript(Script);
			Project.WriteScriptFile("levels.txt", Include);

			string? pluginsFolder = null;

			if (pluginScript is not null)
			{
				pluginsFolder = Path.Combine(Project.Root, "Plugins");
				PluginScriptPath = Path.Combine(pluginsFolder, "Plugin_Demo.script");

				Directory.CreateDirectory(pluginsFolder);
				File.WriteAllText(PluginScriptPath, pluginScript);
			}

			Buffers = [];

			var binding = new LanguageBinding(IrisScriptIds.Language, ".", ["*.txt"], []);
			var profile = new ScriptEngineProfile(new("trng"), [binding], [], [], [], null);
			var workspace = new ScriptWorkspace(Project.Root, Project.ScriptFolder, Project.EngineFolder, profile, new ScriptResourceLocator(AppContext.BaseDirectory))
			{
				PluginsFolder = pluginsFolder
			};

			LanguageBindingContext context = LanguageBindingContext.Create(workspace, binding, new IrisScriptOptions(dialect), Mock.Of<IDocumentSnapshotSource>(), NullLogger.Instance);
			IrisScriptLanguageHost? host = withHost ? new IrisScriptLanguageHost(_dispatcher, () => new Dictionary<string, string>(Buffers)) : null;

			// The feature set is created on the thread of the application, as its diagnostics source requires.
			Set = _dispatcher.Invoke(() => new IrisScriptLanguage(host, labels).CreateFeatures(context));
		}

		public NgProjectFixture Project { get; }

		public Dictionary<string, string> Buffers { get; }

		public string PluginScriptPath { get; } = string.Empty;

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

			void OnUpdated(object? sender, SemanticTokensChangedEventArgs e)
			{
				if (e.DocumentUri == uri && (accept?.Invoke(e.Tokens) ?? true))
					published.TrySetResult(e.Tokens);
			}

			Features.SemanticTokens!.SemanticTokensChanged += OnUpdated;

			try
			{
				Features.DocumentSynchronization!.UpdateDocument(uri, text, 1);

				return await published.Task.WaitAsync(s_timeout);
			}
			finally
			{
				Features.SemanticTokens.SemanticTokensChanged -= OnUpdated;
			}
		}

		public Task RunOnDispatcherAsync(Action action)
			=> _dispatcher.InvokeAsync(action);

		// Runs the trigger, then waits for the first publication of the document that the predicate accepts.
		public async Task<IReadOnlyList<SemanticToken>> WaitForUpdateAsync(string path, Func<IReadOnlyList<SemanticToken>, bool> accept, Action trigger)
		{
			DocumentUri uri = Uri(path);
			var published = new TaskCompletionSource<IReadOnlyList<SemanticToken>>(TaskCreationOptions.RunContinuationsAsynchronously);

			void OnUpdated(object? sender, SemanticTokensChangedEventArgs e)
			{
				if (e.DocumentUri == uri && accept(e.Tokens))
					published.TrySetResult(e.Tokens);
			}

			Features.SemanticTokens!.SemanticTokensChanged += OnUpdated;

			try
			{
				trigger();

				return await published.Task.WaitAsync(s_timeout);
			}
			finally
			{
				Features.SemanticTokens.SemanticTokensChanged -= OnUpdated;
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

	private static bool HasUnknownWords(IReadOnlyList<SemanticToken> tokens)
		=> tokens.Any(token => token.Type is "unknownCommand" or "unknownName");

	[TestMethod]
	public void CreateFeatures_FillsTheAdapterSlots_ForBothDialects()
	{
		foreach (IrisScriptDialect dialect in new[] { IrisScriptDialect.Trng, IrisScriptDialect.Tr4 })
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
		Assert.IsTrue(ranges.Any(range => range.StartLine == 0 && range.EndLine == 4 && range.Kind == FoldingRangeKind.CreateCustom("Section")));
		Assert.IsTrue(ranges.Any(range => range.StartLine == 12 && range.EndLine == 16 && range.Kind == FoldingRangeKind.CreateCustom("Section")));
		Assert.IsTrue(ranges.All(range => range.EndLine > range.StartLine));
	}

	[TestMethod]
	public async Task Folding_Tr4Dialect_FoldsNoRunOfIncludes()
	{
		using var harness = new Harness(IrisScriptDialect.Tr4, withHost: false);

		IReadOnlyList<FoldingRange> ranges = (await harness.Features.Folding!.GetFoldingRangesAsync(new FoldingRangeRequest(Harness.Uri(harness.ScriptPath), Script)))!;

		Assert.IsFalse(ranges.Any(range => range.Kind == FoldingRangeKind.Imports));
		Assert.IsTrue(ranges.Any(range => range.Kind == FoldingRangeKind.Comment));
	}

	[TestMethod]
	public async Task Folding_AFileTheProjectDoesNotReachYet_IsFoldedAsAScript()
	{
		using var harness = new Harness();
		string draft = Path.Combine(harness.Project.ScriptFolder, "draft.txt");

		// A new include that no #INCLUDE names yet.
		File.WriteAllText(draft, Include);

		IReadOnlyList<FoldingRange> ranges = (await harness.Features.Folding!.GetFoldingRangesAsync(new FoldingRangeRequest(Harness.Uri(draft), Include)))!;

		Assert.IsTrue(ranges.Any(range => range.StartLine == 0 && range.EndLine == 2 && range.Kind == FoldingRangeKind.CreateCustom("Section")));
	}

	[TestMethod]
	public async Task TheSymbolFoldingAndLinkProviders_ReadAndParseOnThePool_NotOnTheThreadThatAsks()
	{
		using var harness = new Harness();

		// The context reads the project and parses the document ("call it on a pool thread"); the providers are asked on the UI thread, so a provider that works before it returns would hold
		// that thread (the first refresh of the Outline held it for the includes of a large script). A large text makes the work long enough to tell.
		string large = Script + string.Concat(Enumerable.Repeat("; a comment line that the parser has to classify\r\n", 40000));
		var uri = Harness.Uri(harness.ScriptPath);

		Task<IReadOnlyList<DocumentSymbol>> symbols = harness.Features.DocumentSymbols!.GetDocumentSymbolsAsync(new DocumentSymbolRequest(uri, large));
		bool symbolsWereDone = symbols.IsCompleted;
		_ = await symbols;

		Task<IReadOnlyList<FoldingRange>?> folding = harness.Features.Folding!.GetFoldingRangesAsync(new FoldingRangeRequest(uri, large + "\r\n; again"));
		bool foldingWasDone = folding.IsCompleted;
		_ = await folding;

		Task<IReadOnlyList<DocumentLink>?> links = harness.Features.DocumentLinks!.GetDocumentLinksAsync(new DocumentLinkRequest(uri, large + "\r\n; once more"));
		bool linksWereDone = links.IsCompleted;
		_ = await links;

		Assert.IsFalse(symbolsWereDone, "The symbols were made before the call returned.");
		Assert.IsFalse(foldingWasDone, "The folding ranges were made before the call returned.");
		Assert.IsFalse(linksWereDone, "The links were made before the call returned.");
	}

	[TestMethod]
	public async Task TheSymbolFoldingAndLinkProviders_StopWhenTheRequestIsCanceledWhileTheyWork()
	{
		using var project = new NgProjectFixture();
		project.WriteScript(Script);

		var context = new GatedContext(project);
		DocumentUri uri = Harness.Uri(project.ScriptPath);

		// The request is replaced after the parse has begun: a superseded request must not go on to convert and return what nobody wants (it costs pool time, and the label of a link reads the disk).
		await AssertCanceledWhileWorkingAsync(context, token => new IrisScriptSymbolProvider(context).GetDocumentSymbolsAsync(new DocumentSymbolRequest(uri, Script), token));
		await AssertCanceledWhileWorkingAsync(context, token => new IrisScriptFoldingProvider(context).GetFoldingRangesAsync(new FoldingRangeRequest(uri, Script), token));
		await AssertCanceledWhileWorkingAsync(context, token => new IrisScriptLinkProvider(context).GetDocumentLinksAsync(new DocumentLinkRequest(uri, Script), token));
	}

	private static async Task AssertCanceledWhileWorkingAsync(GatedContext context, Func<CancellationToken, Task> ask)
	{
		using var cancellation = new CancellationTokenSource();

		context.Entered.Reset();
		context.Release.Reset();
		context.Returned.Reset();

		Task work = ask(cancellation.Token);

		Assert.IsTrue(context.Entered.Wait(s_timeout), "The provider did not begin to work.");

		cancellation.Cancel();
		context.Release.Set();

		try
		{
			await work;

			Assert.Fail("The request that was canceled while the provider worked still returned its result.");
		}
		catch (OperationCanceledException)
		{
			Assert.IsTrue(work.IsCanceled);
		}
	}

	[TestMethod]
	public async Task Symbols_ListSectionsWithTheirIncludesAndDefines()
	{
		using var harness = new Harness();

		IReadOnlyList<DocumentSymbol> symbols = await harness.Features.DocumentSymbols!.GetDocumentSymbolsAsync(new DocumentSymbolRequest(Harness.Uri(harness.ScriptPath), Script));

		DocumentSymbol language = symbols.First(symbol => symbol.Name == "[Language]");
		DocumentSymbol level = symbols.First(symbol => symbol.Kind == DocumentSymbolKind.Module);

		Assert.AreEqual(DocumentSymbolKind.Section, language.Kind);
		Assert.AreEqual("First Level", level.Name);
		Assert.IsTrue(language.Children.Any(child => child.Kind == DocumentSymbolKind.File));
		Assert.IsTrue(symbols.SelectMany(symbol => symbol.Children).Any(child => child.Kind == DocumentSymbolKind.Constant && child.Name == "MY_FLAG"));
		Assert.AreEqual("[Language]", language.SelectionRange!.Value.GetText(Script));
	}

	[TestMethod]
	public async Task Symbols_AFileTheProjectDoesNotReachYet_ListsItsSections()
	{
		using var harness = new Harness();
		string draft = Path.Combine(harness.Project.ScriptFolder, "draft.txt");

		File.WriteAllText(draft, Include);

		IReadOnlyList<DocumentSymbol> symbols = await harness.Features.DocumentSymbols!.GetDocumentSymbolsAsync(new DocumentSymbolRequest(Harness.Uri(draft), Include));

		Assert.AreEqual("Second Level", symbols.Single(symbol => symbol.Kind == DocumentSymbolKind.Module).Name);
	}

	[TestMethod]
	public async Task Links_AFileTheProjectDoesNotReachYet_HasItsLinks()
	{
		using var harness = new Harness();
		string draft = Path.Combine(harness.Project.ScriptFolder, "draft.txt");
		const string text = "#INCLUDE \"levels.txt\"\r\n[Level]\r\nName= A\r\n";

		File.WriteAllText(draft, text);

		IReadOnlyList<DocumentLink> links = (await harness.Features.DocumentLinks!.GetDocumentLinksAsync(new DocumentLinkRequest(Harness.Uri(draft), text)))!;

		Assert.AreEqual(harness.IncludePath, links.Single().Target!.LocalPath, ignoreCase: true);
	}

	[TestMethod]
	public async Task Symbols_FilterKeepsTheNamesThatContainTheText()
	{
		using var harness = new Harness();

		IReadOnlyList<DocumentSymbol> symbols = DocumentSymbolFilter.FilterByName((await harness.Features.DocumentSymbols!.GetDocumentSymbolsAsync(new DocumentSymbolRequest(Harness.Uri(harness.ScriptPath), Script)))!, "first level");

		Assert.AreEqual(1, symbols.Count);
		Assert.AreEqual("First Level", symbols[0].Name);
	}

	[TestMethod]
	public async Task Symbols_Tr4Dialect_ListTheSectionsAlone()
	{
		using var harness = new Harness(IrisScriptDialect.Tr4, withHost: false);

		IReadOnlyList<DocumentSymbol> symbols = await harness.Features.DocumentSymbols!.GetDocumentSymbolsAsync(new DocumentSymbolRequest(Harness.Uri(harness.ScriptPath), Script));

		Assert.IsTrue(symbols.All(symbol => symbol.Kind != DocumentSymbolKind.File && symbol.Kind != DocumentSymbolKind.Constant));
		Assert.IsTrue(symbols.SelectMany(symbol => symbol.Children).All(child => child.Kind != DocumentSymbolKind.File));
	}

	[TestMethod]
	public async Task OutlineGroups_ArrangeTheSymbolsInTheFourRootGroups()
	{
		using var harness = new Harness();

		IReadOnlyList<DocumentSymbol> symbols = await harness.Features.DocumentSymbols!.GetDocumentSymbolsAsync(new DocumentSymbolRequest(Harness.Uri(harness.ScriptPath), Script));
		IReadOnlyList<IrisScriptOutlineGroup> groups = IrisScriptOutlineGroups.Group(symbols);

		CollectionAssert.AreEqual(
			new[] { IrisScriptOutlineGroupKind.Sections, IrisScriptOutlineGroupKind.Levels, IrisScriptOutlineGroupKind.Includes, IrisScriptOutlineGroupKind.Defines },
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
		=> Assert.AreEqual(0, IrisScriptOutlineGroups.Group([]).Count);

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
	public async Task Links_TheTooltipOfAMissingFile_ComesFromTheLabels()
	{
		using var harness = new Harness(labels: new IrisScriptLabels { FileNotFoundTooltipFormat = "Datei fehlt: {0}" });

		IReadOnlyList<DocumentLink> links = (await harness.Features.DocumentLinks!.GetDocumentLinksAsync(new DocumentLinkRequest(Harness.Uri(harness.ScriptPath), Script)))!;

		Assert.AreEqual("Datei fehlt: " + Path.Combine(harness.Project.ScriptFolder, "missing.txt"), links[1].Tooltip, ignoreCase: true);
		Assert.AreEqual(harness.IncludePath, links[0].Tooltip, ignoreCase: true);
	}

	[TestMethod]
	public void Labels_AFormatWithoutThePathPlaceholder_IsRefused()
	{
		Assert.AreEqual("{0} (file not found)", new IrisScriptLabels().FileNotFoundTooltipFormat);
		Assert.ThrowsException<ArgumentException>(() => new IrisScriptLabels { FileNotFoundTooltipFormat = "missing" });
		Assert.ThrowsException<ArgumentException>(() => new IrisScriptLabels { FileNotFoundTooltipFormat = " " });
	}

	[TestMethod]
	public async Task Links_AnUnsavedBufferCountsAsAnExistingFile()
	{
		using var harness = new Harness();

		// The host reports the open document; the link reads it as a file that exists.
		harness.Features.DocumentSynchronization!.OpenDocument(Harness.Uri(Path.Combine(harness.Project.ScriptFolder, "missing.txt")), Include, 1);

		IReadOnlyList<DocumentLink> links = (await harness.Features.DocumentLinks!.GetDocumentLinksAsync(new DocumentLinkRequest(Harness.Uri(harness.ScriptPath), Script)))!;

		Assert.IsFalse(links[1].Tooltip!.EndsWith("(file not found)", StringComparison.Ordinal));
	}

	[TestMethod]
	public async Task Links_Tr4Dialect_HasNone()
	{
		using var harness = new Harness(IrisScriptDialect.Tr4, withHost: false);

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
	public async Task SemanticTokens_ATrngScript_GivesANewCommandAndAnOldCommandDifferentKindsAndScopes()
	{
		using var harness = new Harness(IrisScriptDialect.Trng);

		const string text = "[Options]\r\nLoadSave= ENABLED\r\nSnow= SNOW_ALL_OUTSIDE\r\n[Level]\r\nName= First Level\r\nLevel= data\\first,1\r\n"
			+ "Customize= CUST_KEEP_LARA_HP, 5\r\nTriggerGroup= 1, $2000\r\n";

		harness.Project.WriteScript(text);

		IReadOnlyList<SemanticToken> tokens = await harness.WaitForTokensAsync(harness.ScriptPath, text);
		Dictionary<string, SemanticToken> byWord = tokens.GroupBy(token => TextOf(token, text)).ToDictionary(group => group.Key, group => group.First());

		// The commands of the classic TR4 script, and the ones that TRNG added.
		string[] oldCommands = ["LoadSave", "Name", "Level"];
		string[] newCommands = ["Snow", "Customize", "TriggerGroup"];

		foreach (string word in oldCommands)
		{
			Assert.AreEqual("classicCommand", byWord[word].Type, word);
			Assert.AreEqual("support.function.command.irisscript", IrisScriptSemanticTokenScopes.GetScope(byWord[word].Type, byWord[word].Modifiers), word);
		}

		foreach (string word in newCommands)
		{
			Assert.AreEqual("ngCommand", byWord[word].Type, word);
			Assert.AreEqual("entity.other.attribute-name.command.irisscript", IrisScriptSemanticTokenScopes.GetScope(byWord[word].Type, byWord[word].Modifiers), word);
		}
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
		using var harness = new Harness(IrisScriptDialect.Tr4, withHost: false);

		IReadOnlyList<SemanticToken> tokens = await harness.WaitForTokensAsync(harness.ScriptPath, Script);
		SemanticToken snow = tokens.First(token => TextOf(token, Script) == "Snow");
		SemanticToken loadSave = tokens.First(token => TextOf(token, Script) == "LoadSave");

		Assert.IsTrue(snow.HasModifier(IrisScriptSemanticTokenScopes.NotInDialectModifier));
		Assert.IsFalse(loadSave.HasModifier(IrisScriptSemanticTokenScopes.NotInDialectModifier));
		Assert.AreEqual("invalid.deprecated.irisscript", IrisScriptSemanticTokenScopes.GetScope(snow.Type, snow.Modifiers));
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
	public async Task SemanticTokens_AFileTheProjectDoesNotReachYet_IsReadAsAScript()
	{
		using var harness = new Harness();
		string draft = Path.Combine(harness.Project.ScriptFolder, "draft.txt");

		File.WriteAllText(draft, Include);

		IReadOnlyList<SemanticToken> tokens = await harness.WaitForTokensAsync(draft, Include);

		Assert.AreEqual("section", tokens.First(token => TextOf(token, Include) == "[Level]").Type);
		Assert.AreEqual("classicCommand", tokens.First(token => TextOf(token, Include) == "Name").Type);
	}

	[TestMethod]
	public async Task SemanticTokens_AnUnreachedFileThatOpensWithAStringSection_IsReadAsALanguageFile()
	{
		using var harness = new Harness();
		string french = Path.Combine(harness.Project.ScriptFolder, "French.txt");
		const string text = "[Strings]\r\nFirst Level\r\nSecond = line\r\n";

		File.WriteAllText(french, text);

		IReadOnlyList<SemanticToken> tokens = await harness.WaitForTokensAsync(french, text);

		Assert.AreEqual("section", tokens.First(token => TextOf(token, text) == "[Strings]").Type);
		Assert.IsFalse(tokens.Any(token => token.Type is "unknownCommand" or "unknownName"));
	}

	[TestMethod]
	public async Task SemanticTokens_AnEditOfTheLanguageLines_ComputesTheOtherOpenDocumentsAgain()
	{
		using var harness = new Harness();
		string french = Path.Combine(harness.Project.ScriptFolder, "French.txt");

		File.WriteAllText(french, FrenchText);

		await harness.WaitForTokensAsync(harness.ScriptPath, Script);

		// Nothing lists the file yet, so it is read as a script, whose lines are not commands.
		Assert.IsTrue(HasUnknownWords(await harness.WaitForTokensAsync(french, FrenchText)));

		string edited = Script.Replace("File= 0,English.txt\r\n", "File= 0,English.txt\r\nFile= 1,French.txt\r\n");

		// The edit is of the script alone; the tokens of the other open document change with the kind the project gives it.
		IReadOnlyList<SemanticToken> tokens = await harness.WaitForUpdateAsync(french, token => !HasUnknownWords(token), () => harness.Features.DocumentSynchronization!.UpdateDocument(Harness.Uri(harness.ScriptPath), edited, 2));

		Assert.IsFalse(HasUnknownWords(tokens));
	}

	[TestMethod]
	public async Task SemanticTokens_AnIncludeAddedByAnEdit_LeavesTheTokensOfTheNewFileAsTheyAre()
	{
		using var harness = new Harness();
		string extra = Path.Combine(harness.Project.ScriptFolder, "extra.txt");

		File.WriteAllText(extra, Include);

		await harness.WaitForTokensAsync(harness.ScriptPath, Script);
		await harness.WaitForTokensAsync(extra, Include);

		// The include makes the file a project file; it is a script either way, so its tokens do not change and nothing is published.
		bool published = false;

		harness.Features.SemanticTokens!.SemanticTokensChanged += (_, e) => published |= e.DocumentUri == Harness.Uri(extra);
		harness.Features.DocumentSynchronization!.UpdateDocument(Harness.Uri(harness.ScriptPath), Script + "#INCLUDE \"extra.txt\"\r\n", 2);

		await Task.Delay(TimeSpan.FromMilliseconds(500.0));

		Assert.IsFalse(published);
		Assert.IsTrue(harness.Features.SemanticTokens.GetSemanticTokens(Harness.Uri(extra)).Tokens.Count > 0);
	}

	[TestMethod]
	public async Task NotifyFilesChanged_AnEditOnDisk_ComputesTheOpenDocumentsAgain()
	{
		using var harness = new Harness();
		string french = Path.Combine(harness.Project.ScriptFolder, "French.txt");

		File.WriteAllText(french, FrenchText);

		// Only the French file is open; the script is read from disk.
		Assert.IsTrue(HasUnknownWords(await harness.WaitForTokensAsync(french, FrenchText)));

		// Another program lists the file in the script, and the workbench file watcher tells the binding.
		harness.Project.WriteScript(Script.Replace("File= 0,English.txt\r\n", "File= 0,English.txt\r\nFile= 1,French.txt\r\n"));

		var notifications = (IIrisScriptProjectNotifications)harness.Features.DocumentSynchronization!;
		IReadOnlyList<SemanticToken> tokens = await harness.WaitForUpdateAsync(french, token => !HasUnknownWords(token), () => notifications.NotifyFilesChanged([harness.ScriptPath]));

		Assert.IsFalse(HasUnknownWords(tokens));
	}

	[TestMethod]
	public async Task NotifyFilesChanged_NoPath_DoesNothing()
	{
		using var harness = new Harness();
		string french = Path.Combine(harness.Project.ScriptFolder, "French.txt");

		File.WriteAllText(french, FrenchText);

		await harness.WaitForTokensAsync(french, FrenchText);

		harness.Project.WriteScript(Script.Replace("File= 0,English.txt\r\n", "File= 0,English.txt\r\nFile= 1,French.txt\r\n"));

		bool published = false;

		harness.Features.SemanticTokens!.SemanticTokensChanged += (_, _) => published = true;
		((IIrisScriptProjectNotifications)harness.Features.DocumentSynchronization!).NotifyFilesChanged([]);

		await Task.Delay(TimeSpan.FromMilliseconds(500.0));

		Assert.IsFalse(published);
	}

	[TestMethod]
	public async Task SaveDocument_AChangedPluginScript_ComputesTheOpenDocumentsAgain()
	{
		using var harness = new Harness(pluginScript: "<START_CONSTANTS>\r\nPLUGIN_OTHER_FLAG:$40\r\n<END>\r\n");
		const string text = "[Level]\r\nName= A\r\nSnow= PLUGIN_DEMO_FLAG\r\n";

		harness.Project.WriteScript(text);

		IReadOnlyList<SemanticToken> before = await harness.WaitForTokensAsync(harness.ScriptPath, text);

		Assert.AreNotEqual("pluginConstant", before.First(token => TextOf(token, text) == "PLUGIN_DEMO_FLAG").Type);

		// The plugin script gains the constant on disk, and a save in the editor reads the project and its environment again.
		File.WriteAllText(harness.PluginScriptPath, "<START_CONSTANTS>\r\nPLUGIN_OTHER_FLAG:$40\r\nPLUGIN_DEMO_FLAG:$41\r\n<END>\r\n");

		IReadOnlyList<SemanticToken> after = await harness.WaitForUpdateAsync(
			harness.ScriptPath,
			tokens => tokens.Any(token => TextOf(token, text) == "PLUGIN_DEMO_FLAG" && token.Type == "pluginConstant"),
			() => harness.Features.DocumentSynchronization!.MarkDocumentSaved(Harness.Uri(harness.ScriptPath)));

		Assert.AreEqual("pluginConstant", after.First(token => TextOf(token, text) == "PLUGIN_DEMO_FLAG").Type);
	}

	[TestMethod]
	[Timeout(90000)]
	public async Task Providers_CalledOnTheDispatcherThread_DoNotDeadlockWithATokenCompute()
	{
		using var harness = new Harness();
		DocumentUri uri = Harness.Uri(harness.ScriptPath);

		// The application thread opens a document again for each text and asks for the folding and the outline of a text a little ahead of
		// the synchronized one, as an editor does with the live text, while the semantic tokens of the earlier texts compute on pool
		// threads. A lock held across a call back to this thread would wait for the thread that waits for the lock.
		Task application = harness.RunOnDispatcherAsync(() =>
		{
			for (int version = 1; version <= 300; version++)
			{
				string text = Script + new string(' ', version);

				harness.Features.DocumentSynchronization!.OpenDocument(uri, text, version);
				harness.Features.Folding!.GetFoldingRangesAsync(new FoldingRangeRequest(uri, text + "x")).GetAwaiter().GetResult();
				harness.Features.DocumentSymbols!.GetDocumentSymbolsAsync(new DocumentSymbolRequest(uri, text + "y")).GetAwaiter().GetResult();
			}
		});

		Assert.AreSame(application, await Task.WhenAny(application, Task.Delay(s_timeout)), "The application thread did not finish: it is waiting for a lock.");

		await application;
	}

	[TestMethod]
	public void SemanticTokens_AComputeThatFinishesAfterClose_DoesNotCacheTheDocument()
	{
		using var project = new NgProjectFixture();
		var context = new GatedContext(project);
		var source = new IrisScriptSemanticTokensSource(context);
		DocumentUri uri = Harness.Uri(project.ScriptPath);

		source.OpenDocument(uri, NgProjectFixture.ValidScript, 1);

		Assert.IsTrue(context.Entered.Wait(s_timeout));

		// The compute has passed its check and is about to parse; the document is closed now.
		source.CloseDocument(uri);
		context.Release.Set();

		Assert.IsTrue(context.Returned.Wait(s_timeout));
		Assert.IsTrue(SpinWait.SpinUntil(() => !context.IsCached(uri), TimeSpan.FromSeconds(5.0)), "The closed document stays in the cache.");
		Assert.AreEqual(0, source.GetSemanticTokens(uri).Tokens.Count);
	}

	[TestMethod]
	public void SemanticTokens_AComputeThatFinishesAfterDispose_PublishesNothing()
	{
		using var project = new NgProjectFixture();
		var context = new GatedContext(project);
		var source = new IrisScriptSemanticTokensSource(context);
		DocumentUri uri = Harness.Uri(project.ScriptPath);
		bool published = false;

		source.SemanticTokensChanged += (_, _) => published = true;
		source.OpenDocument(uri, NgProjectFixture.ValidScript, 1);

		Assert.IsTrue(context.Entered.Wait(s_timeout));

		source.Dispose();
		context.Release.Set();

		Assert.IsTrue(context.Returned.Wait(s_timeout));

		Thread.Sleep(500);

		Assert.IsFalse(published);
		Assert.AreEqual(0, source.GetSemanticTokens(uri).Tokens.Count);
		Assert.IsFalse(context.IsCached(uri));

		// A report after the disposal computes nothing.
		source.UpdateDocument(uri, NgProjectFixture.ValidScript, 2);

		Thread.Sleep(300);

		Assert.IsFalse(published);
	}

	[TestMethod]
	public async Task DisposingTheFeatureSet_StopsTheSemanticTokens()
	{
		using var harness = new Harness();
		bool published = false;

		await harness.Set.DisposeAsync();

		harness.Features.SemanticTokens!.SemanticTokensChanged += (_, _) => published = true;
		harness.Features.DocumentSynchronization!.UpdateDocument(Harness.Uri(harness.ScriptPath), Script, 1);

		await Task.Delay(TimeSpan.FromMilliseconds(500.0));

		Assert.IsFalse(published);
	}

	[TestMethod]
	public async Task SemanticTokens_OnlyTheNewestReportOfADocumentPublishes()
	{
		using var harness = new Harness();
		DocumentUri uri = Harness.Uri(harness.ScriptPath);
		var versions = new List<long?>();
		var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		harness.Features.SemanticTokens!.SemanticTokensChanged += (_, e) =>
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

		foreach (string type in global::IrisScript.LanguageService.IrisScriptSemanticTokenLegend.TokenTypes)
		{
			string? scope = IrisScriptSemanticTokenScopes.GetScope(type, noModifiers);

			if (type is "number" or "string")
				Assert.IsNull(scope, type);
			else
				StringAssert.EndsWith(scope, IrisScriptSemanticTokenScopes.LanguageSuffix, type);
		}

		Assert.AreEqual("entity.name.tag.section.irisscript", IrisScriptSemanticTokenScopes.GetScope("section", noModifiers));
		Assert.AreEqual("support.function.command.irisscript", IrisScriptSemanticTokenScopes.GetScope("classicCommand", noModifiers));
		Assert.AreEqual("entity.other.attribute-name.command.irisscript", IrisScriptSemanticTokenScopes.GetScope("ngCommand", noModifiers));
		Assert.AreEqual("constant.language.mnemonic.irisscript", IrisScriptSemanticTokenScopes.GetScope("pluginConstant", noModifiers));
		Assert.AreEqual("keyword.control.directive.irisscript", IrisScriptSemanticTokenScopes.GetScope("directive", noModifiers));
		Assert.IsNull(IrisScriptSemanticTokenScopes.GetScope("notALegendType", noModifiers));
	}

	[TestMethod]
	public void SemanticTokenTypes_FollowTheOrderOfTheLegend()
	{
		string[] names = [.. Enum.GetNames<global::IrisScript.LanguageService.IrisScriptTokenType>()];

		Assert.AreEqual(names.Length, global::IrisScript.LanguageService.IrisScriptSemanticTokenLegend.TokenTypes.Count);

		for (int i = 0; i < names.Length; i++)
		{
			string legend = global::IrisScript.LanguageService.IrisScriptSemanticTokenLegend.TokenTypes[i];

			// The enum member Text is the legend's string.
			Assert.IsTrue(names[i].Equals(legend, StringComparison.OrdinalIgnoreCase) || (names[i] == "Text" && legend == "string"), $"{names[i]} / {legend}");
		}
	}

	private static async Task<DefinitionLocation?> DefinitionAtAsync(Harness harness, string path, string text, string word, string after = "")
	{
		int start = text.IndexOf(word, after.Length == 0 ? 0 : text.IndexOf(after, StringComparison.Ordinal), StringComparison.Ordinal);

		Assert.IsTrue(start >= 0, word);

		// F12 and a Ctrl+click both ask with the word under the caret and its offset, and no discriminator.
		return await harness.Features.Definitions!.GetDefinitionAsync(new DefinitionRequest(Harness.Uri(path), text, word, symbolOffset: start + 1));
	}

	[TestMethod]
	public async Task Definitions_ANameOfADefine_IsTheDefineLineOfTheSameFile()
	{
		using var harness = new Harness(withHost: false);
		string text = "#DEFINE MY_FLAG 5\r\n[Level]\r\nName= A\r\nSnow= MY_FLAG\r\n";

		DefinitionLocation? location = await DefinitionAtAsync(harness, harness.ScriptPath, text, "MY_FLAG", after: "Snow=");

		Assert.IsNotNull(location);
		Assert.IsNull(location.DocumentUri, "The define is in the document that asked.");
		Assert.AreEqual(new TextPositionRange(new TextPosition(0, 8), new TextPosition(0, 15)), location.TargetRange, "The name of the define.");
	}

	[TestMethod]
	public async Task Definitions_AnIncludedFile_IsTheFile_AndAMissingOneIsNothing()
	{
		using var harness = new Harness(withHost: false);

		DefinitionLocation? found = await DefinitionAtAsync(harness, harness.ScriptPath, Script, "levels.txt");
		DefinitionLocation? missing = await DefinitionAtAsync(harness, harness.ScriptPath, Script, "missing.txt");

		Assert.IsNotNull(found);
		Assert.AreEqual(Harness.Uri(harness.IncludePath), found.DocumentUri);
		Assert.IsNull(missing, "There is no file to go to.");
	}

	[TestMethod]
	public async Task Definitions_ALevelName_AndItsStringOfALanguageFile_GoToEachOther()
	{
		using var harness = new Harness(withHost: false);

		DefinitionLocation? toScript = await DefinitionAtAsync(harness, harness.LanguagePath, NgProjectFixture.ValidLanguage, "First Level");
		DefinitionLocation? toString = await DefinitionAtAsync(harness, harness.ScriptPath, Script, "First Level");

		Assert.IsNotNull(toScript);
		Assert.AreEqual(Harness.Uri(harness.ScriptPath), toScript.DocumentUri, "A level name of a language file goes to the Name= of the level.");
		Assert.AreEqual(Script.Split("\r\n").ToList().FindIndex(line => line.StartsWith("Name= First Level", StringComparison.Ordinal)), toScript.TargetRange.Start.Line);

		Assert.IsNotNull(toString);
		Assert.AreEqual(Harness.Uri(harness.LanguagePath), toString.DocumentUri, "The Name= of a level goes to its string.");
		Assert.AreEqual(1, toString.TargetRange.Start.Line);
	}

	[TestMethod]
	public async Task Definitions_APluginAndItsConstant_GoToTheScriptOfThePlugin()
	{
		using var harness = new Harness(pluginScript: "<START_CONSTANTS>\r\nPLUGIN_OTHER:$40\r\n  PLUGIN_DEMO_FLAG : $41\r\n<END>\r\n", withHost: false);
		string text = "[Options]\r\nPlugin= 1, Plugin_Demo, 0\r\n[Level]\r\nName= A\r\nSnow= PLUGIN_DEMO_FLAG\r\n";

		DefinitionLocation? plugin = await DefinitionAtAsync(harness, harness.ScriptPath, text, "Plugin_Demo");
		DefinitionLocation? constant = await DefinitionAtAsync(harness, harness.ScriptPath, text, "PLUGIN_DEMO_FLAG");

		Assert.IsNotNull(plugin);
		Assert.AreEqual(Harness.Uri(harness.PluginScriptPath), plugin.DocumentUri);
		Assert.AreEqual(new TextPosition(0, 0), plugin.TargetRange.Start, "The plugin opens at the top of its script.");

		Assert.IsNotNull(constant);
		Assert.AreEqual(Harness.Uri(harness.PluginScriptPath), constant.DocumentUri);
		Assert.AreEqual(new TextPositionRange(new TextPosition(2, 2), new TextPosition(2, 18)), constant.TargetRange, "The line of the constant in the script.");
	}

	[TestMethod]
	public async Task Definitions_AnItemOfTheLanguage_IsNoPlaceInTheProject()
	{
		using var harness = new Harness(withHost: false);
		string text = "[Options]\r\nDefaultWindowsFont= ENABLED\r\n[Level]\r\nName= A\r\nSnow= SNOW_ALL_OUTSIDE\r\n";

		Assert.IsNull(await DefinitionAtAsync(harness, harness.ScriptPath, text, "DefaultWindowsFont"), "A command.");
		Assert.IsNull(await DefinitionAtAsync(harness, harness.ScriptPath, text, "SNOW_ALL_OUTSIDE"), "A constant.");
		Assert.IsNull(await DefinitionAtAsync(harness, harness.ScriptPath, text, "[Options]"), "A header.");
	}

	[TestMethod]
	public async Task Definitions_ARequestWithADiscriminator_IsStillLookedUpByNameInTheDocument()
	{
		using var harness = new Harness(withHost: false);

		DefinitionLocation? location = await harness.Features.Definitions!.GetDefinitionAsync(
			new DefinitionRequest(Harness.Uri(harness.ScriptPath), Script, "MY_FLAG", new IrisScriptObjectDiscriminator(IrisScriptObjectType.Define)));

		Assert.IsNotNull(location);
		Assert.AreEqual(Script.Split("\r\n").ToList().FindIndex(line => line.StartsWith("#DEFINE MY_FLAG", StringComparison.Ordinal)), location.TargetRange.Start.Line);
	}

	[TestMethod]
	public async Task Definitions_ALevelName_IsFoundWithoutRegardToLetterCase_InBothDirections()
	{
		using var harness = new Harness(withHost: false);

		DefinitionLocation? toScript = await DefinitionAtAsync(harness, harness.LanguagePath, "[Strings]\r\nFIRST LEVEL\r\n", "FIRST LEVEL");
		DefinitionLocation? toString = await DefinitionAtAsync(harness, harness.ScriptPath, "[Level]\r\nName= first level\r\n", "first level");

		Assert.IsNotNull(toScript);
		Assert.AreEqual(Harness.Uri(harness.ScriptPath), toScript.DocumentUri);
		Assert.IsNotNull(toString);
		Assert.AreEqual(Harness.Uri(harness.LanguagePath), toString.DocumentUri);
		Assert.AreEqual(1, toString.TargetRange.Start.Line);
	}

	[TestMethod]
	public async Task Definitions_AFirstLevelOfTheScript_WinsOverALaterOneOfTheSameName_IncludesReadWhereTheyStand()
	{
		using var harness = new Harness(withHost: false);

		harness.Project.WriteScript("[Language]\r\nFile= 0,English.txt\r\n\r\n[Level]\r\nName= First Level\r\n#INCLUDE \"levels.txt\"\r\n[Level]\r\nName= first level\r\n");
		harness.Project.WriteScriptFile("levels.txt", "[Level]\r\nName= FIRST LEVEL\r\n");

		DefinitionLocation? location = await DefinitionAtAsync(harness, harness.LanguagePath, NgProjectFixture.ValidLanguage, "First Level");

		Assert.IsNotNull(location);
		Assert.AreEqual(Harness.Uri(harness.ScriptPath), location.DocumentUri, "The first Name= is the one before the include.");
		Assert.AreEqual(4, location.TargetRange.Start.Line);
	}

	[TestMethod]
	public async Task Definitions_AStringOfASecondLanguage_StandsForTheStringOfTheMainLanguageAtTheSameIndex()
	{
		using var harness = new Harness(withHost: false);
		const string french = "[Strings]\r\nPremier Niveau\r\n\r\n[PSXStrings]\r\nTexte PSX\r\n\r\n[PCStrings]\r\nTexte PC\r\n";

		harness.Project.WriteScript("[Language]\r\nFile= 0,English.txt\r\nFile= 1,French.txt\r\n\r\n[Level]\r\nName= First Level\r\n");
		harness.Project.WriteScriptFile("French.txt", french);

		string frenchPath = Path.Combine(harness.Project.ScriptFolder, "French.txt");
		DefinitionLocation? level = await DefinitionAtAsync(harness, frenchPath, french, "Premier Niveau");
		DefinitionLocation? other = await DefinitionAtAsync(harness, frenchPath, french, "Texte PC");

		Assert.IsNotNull(level);
		Assert.AreEqual(Harness.Uri(harness.ScriptPath), level.DocumentUri, "The text of index 0 stands for the level of the main file.");
		Assert.AreEqual(5, level.TargetRange.Start.Line);
		Assert.IsNull(other, "The main file names no level at that index.");
	}

	[TestMethod]
	public void Definitions_ALookup_LeavesTheCacheAndTheFilesVersionOfTheContextAsTheDocumentThatAskedLeftThem()
	{
		using var project = new NgProjectFixture();
		var context = new IrisScriptProjectContext(NgDialect.Trng, () => NgScripterOptionsBuilder.Create(project.CreateWorkspace()), new IrisScriptOpenBuffers());
		var sources = new IrisScriptSourceDefinitions(context);

		project.WriteScriptFile("levels.txt", "[Level]\r\nName= Second Level\r\n");

		string text = NgProjectFixture.ValidLanguage;
		DocumentUri language = Harness.Uri(Path.Combine(project.ScriptFolder, "English.txt"));
		DefinitionLocation? location = sources.Find(language, text, text.IndexOf("First Level", StringComparison.Ordinal) + 1);

		Assert.IsNotNull(location, "The level of the script is found, which reads the script and the language file.");
		Assert.AreEqual(1, context.CachedDocumentCount, "Only the document that asked is cached; the files that were read for it are not.");
		Assert.AreEqual(1, context.FilesVersion, "The project was read once, and no document that was merely read resets it.");
	}

	[TestMethod]
	public async Task Definitions_APluginConstantThatAConstantOfTheLanguageShadows_IsTheConstantOfTheLanguage()
	{
		using var harness = new Harness(pluginScript: "<START_CONSTANTS>\r\nSNOW_ALL_OUTSIDE:$40\r\nPLUGIN_DEMO_FLAG:$41\r\n<END>\r\n", withHost: false);
		string text = "[Level]\r\nName= A\r\nSnow= SNOW_ALL_OUTSIDE\r\nSnow= PLUGIN_DEMO_FLAG\r\n";

		DefinitionLocation? shadowed = await DefinitionAtAsync(harness, harness.ScriptPath, text, "SNOW_ALL_OUTSIDE");
		DefinitionLocation? own = await DefinitionAtAsync(harness, harness.ScriptPath, text, "PLUGIN_DEMO_FLAG");

		Assert.IsNull(shadowed, "The compiler resolves the constant of the language first, so its entry of the catalog is the definition.");
		Assert.IsNotNull(own);
	}

	[TestMethod]
	public async Task Definitions_APluginOfASubfolder_IsTheOneOfTheFirstFolderInTheOrderOfTheNamesWithoutRegardToCase()
	{
		using var harness = new Harness(pluginScript: "<START_CONSTANTS>\r\n<END>\r\n", withHost: false);
		string plugins = Path.GetDirectoryName(harness.PluginScriptPath) ?? string.Empty;

		File.Delete(harness.PluginScriptPath);

		foreach (string folder in new[] { "B", "a" })
		{
			Directory.CreateDirectory(Path.Combine(plugins, folder));
			File.WriteAllText(Path.Combine(plugins, folder, "Plugin_Demo.script"), "<START_CONSTANTS>\r\n<END>\r\n");
		}

		DefinitionLocation? location = await DefinitionAtAsync(harness, harness.ScriptPath, "[Options]\r\nPlugin= 1, Plugin_Demo, 0\r\n", "Plugin_Demo");

		Assert.IsNotNull(location);
		Assert.AreEqual(Harness.Uri(Path.Combine(plugins, "a", "Plugin_Demo.script")), location.DocumentUri);
	}
}
