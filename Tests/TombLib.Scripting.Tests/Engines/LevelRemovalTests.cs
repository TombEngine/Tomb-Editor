using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using TombLib.Scripting.Engines.Integration;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Tests.Editing;

namespace TombLib.Scripting.Tests.Engines;

/// <summary>
/// Taking a level out of the scripts, for the integration of every engine: what a registration added is gone and every other byte stays, and what cannot be told apart from other code is left alone.
/// </summary>
[TestClass]
public class LevelRemovalTests
{
	private static readonly string s_projectFolder = Path.Combine(Path.GetTempPath(), "Project");
	private static readonly string s_root = Path.Combine(s_projectFolder, "Script");
	private static readonly string s_scriptPath = Path.Combine(s_root, "script");
	private static readonly string s_languagePath = Path.Combine(s_root, "language");
	private static readonly string s_stringsPath = Path.Combine(s_root, "strings.json5");

	private const string Iris = "[Options]\r\nPlugin= 0, Video, IGNORE\r\n\r\n[Level]\r\nName= Caves\r\nLevel= DATA\\CAVES, 110\r\n";
	private const string IrisLanguage = "[Strings]\r\nCaves\r\nOther\r\nEMPTY STRING SLOT 1\r\nEMPTY STRING SLOT 2\r\n[PSXStrings]\r\nPress\r\n[ExtraNG]\r\n0: First\r\n";
	private const string GameFlow = "OPTIONS:\r\n\tGAME: TR3\r\nEND:\r\n\r\nLEVEL: Jungle\r\n\tTRACK: 1\r\nEND:\r\n";
	private const string Ten = "-- Flow\r\n\r\nJungle = TEN.Flow.Level()\r\nJungle.nameKey = \"Jungle\"\r\nTEN.Flow.AddLevel(Jungle)\r\n";
	private const string TenLanguage = "local strings =\r\n{\r\n\tJungle = { \"Jungle\" },\r\n}\r\n\r\nTEN.Flow.SetStrings(strings)\r\n";
	private const string Trx = "{\n    \"engine\": 2,\n    \"levels\": [\n        // Level 0: Great Wall\n        {\n            \"path\": \"level1.tr2\",\n            \"music_track\": 3,\n        },\n    ],\n}\n";
	private const string TrxStrings = "{\n    \"levels\": [\n        {\n            \"title\": \"Great Wall\",\n        },\n    ],\n}\n";

	private static readonly LevelRegistration s_level = new("My Level", "MyLevel", 5, true);

	private sealed class Project
	{
		private readonly Dictionary<string, string> _texts;

		public Project(string integration, string script, string? language = null, string? strings = null)
		{
			_texts = new(StringComparer.OrdinalIgnoreCase) { [s_scriptPath] = script };

			if (language is not null)
				_texts[s_languagePath] = language;

			if (strings is not null)
				_texts[s_stringsPath] = strings;

			var workspace = new ScriptWorkspace(s_projectFolder, s_root, Path.Combine(s_projectFolder, "Engine"), new ScriptEngineProfile(new(integration), [], [], [], [], null), new ScriptResourceLocator(AppContext.BaseDirectory))
			{
				MainScriptFile = s_scriptPath,
				DefaultLanguageFile = s_languagePath
			};

			Integration = ScriptIntegrationRegistry.Create(new(integration), workspace, new Files(_texts)) ?? throw new InvalidOperationException("No integration " + integration);
		}

		public IEngineScriptIntegration Integration { get; }

		public string Script => _texts[s_scriptPath];

		public string Language => _texts[s_languagePath];

		public string Strings => _texts[s_stringsPath];

		public async Task RegisterAsync(LevelRegistration level)
			=> Apply(await Integration.RegisterLevelAsync(level, CancellationToken.None));

		public async Task<bool> RemoveAsync(string level)
		{
			WorkspaceEdit edit = await Integration.RemoveLevelAsync(level, CancellationToken.None);

			Apply(edit);

			return edit.HasChanges;
		}

		private void Apply(WorkspaceEdit edit)
		{
			foreach (TextDocumentEdit change in edit.DocumentEdits)
			{
				string path = change.DocumentUri.LocalPath ?? string.Empty;

				_texts[path] = WorkspaceEditText.Apply(_texts.GetValueOrDefault(path, string.Empty), new WorkspaceEdit([change]));
			}
		}
	}

	private sealed class Files(Dictionary<string, string> texts) : IDocumentSnapshotSource
	{
		public Task<ITextSnapshot?> GetSnapshotAsync(string filePath, CancellationToken cancellationToken = default)
			=> Task.FromResult<ITextSnapshot?>(texts.TryGetValue(filePath, out string? text) ? new StringTextSnapshot(text) : null);
	}

	private static Project Create(string integration)
		=> integration switch
		{
			"tr4" or "trng" => new Project(integration, Iris, IrisLanguage),
			"tr2" or "tr3" => new Project(integration, GameFlow, IrisLanguage),
			"ten" => new Project(integration, Ten, TenLanguage),
			_ => new Project(integration, Trx, null, TrxStrings)
		};

	[TestMethod]
	[DataRow("tr4")]
	[DataRow("trng")]
	[DataRow("tr2")]
	[DataRow("tr3")]
	[DataRow("ten")]
	[DataRow("trx")]
	public async Task RemovingALevel_TakesBackItsRegistration(string integration)
	{
		Project before = Create(integration);
		Project project = Create(integration);

		await project.RegisterAsync(s_level);

		Assert.AreEqual(new LevelScriptStatus(true, true), await project.Integration.GetLevelStatusAsync("My Level", CancellationToken.None));
		Assert.IsTrue(await project.RemoveAsync("My Level"));

		AssertSameLines(before.Script, project.Script);
		Assert.AreEqual(new LevelScriptStatus(false, false), await project.Integration.GetLevelStatusAsync("My Level", CancellationToken.None));

		if (integration is "trx")
			AssertSameLines(before.Strings, project.Strings);
		else
			AssertSameLines(before.Language, project.Language);
	}

	// A registration writes the line breaks of the platform, which on Linux are not those of these texts.
	private static void AssertSameLines(string expected, string actual)
		=> Assert.AreEqual(expected.ReplaceLineEndings("\n"), actual.ReplaceLineEndings("\n"));

	[TestMethod]
	[DataRow("tr4", "Caves")]
	[DataRow("tr3", "Jungle")]
	[DataRow("ten", "Jungle")]
	[DataRow("trx", "Great Wall")]
	public async Task RemovingTheFirstLevel_KeepsTheOneBelowIt(string integration, string first)
	{
		Project project = Create(integration);

		await project.RegisterAsync(s_level);

		Assert.IsTrue(await project.RemoveAsync(first));
		Assert.AreEqual(new LevelScriptStatus(false, false), await project.Integration.GetLevelStatusAsync(first, CancellationToken.None));
		Assert.AreEqual(new LevelScriptStatus(true, true), await project.Integration.GetLevelStatusAsync("My Level", CancellationToken.None));
	}

	[TestMethod]
	[DataRow("tr4")]
	[DataRow("tr3")]
	[DataRow("ten")]
	[DataRow("trx")]
	public async Task ALevelThatTheScriptsDoNotHave_ChangesNothing(string integration)
		=> Assert.IsFalse(await Create(integration).RemoveAsync("Nowhere"));

	[TestMethod]
	public async Task Iris_AStockString_BecomesAFreeSlot_AndAnNgStringIsDeleted()
	{
		var stock = new Project("trng", Iris, IrisLanguage);

		_ = await stock.RemoveAsync("Caves");

		Assert.IsTrue(stock.Language.StartsWith("[Strings]\r\nEMPTY STRING SLOT 3\r\nOther\r\n", StringComparison.Ordinal), "The strings are read by position, so the line stays: " + stock.Language);

		const string NoSlots = "[Strings]\r\nCaves\r\n[ExtraNG]\r\n0: First\r\n";
		var ng = new Project("trng", Iris, NoSlots);

		await ng.RegisterAsync(s_level);
		StringAssert.Contains(ng.Language, "1: My Level");

		_ = await ng.RemoveAsync("My Level");
		AssertSameLines(NoSlots, ng.Language);
	}

	[TestMethod]
	[DataRow("tr4", Iris + "\r\n[Level]\r\nName= Caves\r\nLevel= DATA\\CAVES2, 1\r\n", IrisLanguage, "Caves")]
	[DataRow("trng", Iris + "\r\n[Level]\r\nName= Caves\r\nLevel= DATA\\CAVES2, 1\r\n", IrisLanguage, "Caves")]
	[DataRow("tr2", GameFlow + "\r\nLEVEL: Jungle\r\n\tTRACK: 2\r\nEND:\r\n", IrisLanguage, "Jungle")]
	[DataRow("tr3", GameFlow + "\r\nLEVEL: Jungle\r\n\tTRACK: 2\r\nEND:\r\n", IrisLanguage, "Jungle")]
	[DataRow("ten", Ten + "\r\nJungle2 = TEN.Flow.Level()\r\nTEN.Flow.AddLevel(Jungle2)\r\n", "local strings =\r\n{\r\n\tJungle = { \"Jungle\" },\r\n\tJungle2 = { \"Jungle\" },\r\n}\r\n", "Jungle")]
	public async Task ANameThatSeveralLevelsHave_ChangesNothing(string integration, string script, string language, string level)
	{
		var project = new Project(integration, script, language);

		Assert.IsFalse(await project.RemoveAsync(level), "The name does not tell which level is meant.");
		Assert.AreEqual(script, project.Script);
		Assert.AreEqual(language, project.Language);
	}

	[TestMethod]
	[DataRow("Legend= Caves")]
	[DataRow("Puzzle= 1, Caves ; a note, $0000, $0320")]
	[DataRow("Puzzle= 1, >\r\n Caves, $0000")]
	public async Task Iris_AStringThatAnotherCommandUses_Stays(string command)
	{
		string other = "[Level]\r\nName= Other\r\n" + command + "\r\nLevel= DATA\\OTHER, 1\r\n";
		var project = new Project("tr4", Iris + "\r\n" + other, IrisLanguage);

		Assert.IsTrue(await project.RemoveAsync("Caves"));
		Assert.AreEqual("[Options]\r\nPlugin= 0, Video, IGNORE\r\n\r\n" + other, project.Script);
		Assert.AreEqual(IrisLanguage, project.Language);
	}

	// The first strings of the language file that ships: the title load screen, 38 slots, and then the texts of the engine, which it reads by position.
	private static string StockLanguage(bool hasFreeSlots)
		=> "[Strings]\r\nTitle Load Screen\r\n"
			+ string.Concat(Enumerable.Range(1, 38).Select(number => hasFreeSlots ? $"EMPTY STRING SLOT {number:00}\r\n" : $"Level {number}\r\n"))
			+ "\r\n; Inventory Strings\r\n\r\nCompass\r\nLoad\r\n[PSXStrings]\r\nPress\r\n[ExtraNG]\r\n0: First\r\n";

	[TestMethod]
	[DataRow("tr4", true)]
	[DataRow("trng", true)]
	[DataRow("trng", false)]
	public async Task Iris_AnEngineStringWithTheNameOfTheLevel_Stays(string integration, bool hasFreeSlots)
	{
		string language = StockLanguage(hasFreeSlots);
		var project = new Project(integration, Iris, language);

		await project.RegisterAsync(s_level with { LevelName = "Compass" });

		Assert.IsTrue(await project.RemoveAsync("Compass"));
		AssertSameLines(Iris, project.Script);
		AssertSameLines(language.Replace("SLOT 01", "SLOT 1", StringComparison.Ordinal), project.Language);

		// The status still finds the string of the engine, so an agent may ask again.
		Assert.IsFalse(await project.RemoveAsync("Compass"));
		AssertSameLines(language.Replace("SLOT 01", "SLOT 1", StringComparison.Ordinal), project.Language);
	}

	[TestMethod]
	[DataRow("tr4", Iris, IrisLanguage, "Other")]
	[DataRow("trng", Iris, IrisLanguage, "First")]
	[DataRow("ten", Ten, "local strings =\r\n{\r\n\tcrowbar = { \"Crowbar\" },\r\n}\r\n", "Crowbar")]
	public async Task AStringWithoutAScriptEntry_Stays(string integration, string script, string language, string level)
	{
		var project = new Project(integration, script, language);

		Assert.IsFalse(await project.RemoveAsync(level), "Nothing ties the string to a level.");
		Assert.AreEqual(script, project.Script);
		Assert.AreEqual(language, project.Language);
	}

	[TestMethod]
	public async Task Iris_AStringThatOnlyTheLevelItselfUses_Goes()
	{
		var project = new Project("tr4", "[Level]\r\nName= Caves\r\nLegend= Caves\r\nLevel= DATA\\CAVES, 1\r\n", IrisLanguage);

		Assert.IsTrue(await project.RemoveAsync("Caves"));
		StringAssert.Contains(project.Language, "EMPTY STRING SLOT 3");
	}

	[TestMethod]
	public async Task Iris_TheCommentOfTheNextLevel_AndAHeaderOnTheLastLine_Stay()
	{
		var project = new Project("tr4", "[Level]\r\nName= Caves ; first\r\nLevel= DATA\\CAVES, 1\r\n\r\n; The second level\r\n[Level]", IrisLanguage);

		_ = await project.RemoveAsync("Caves");

		Assert.AreEqual("; The second level\r\n[Level]", project.Script);
	}

	[TestMethod]
	public async Task GameFlow_ABlockWithoutItsEnd_IsLeftAlone()
	{
		const string Open = "LEVEL: Jungle\r\n\tTRACK: 1\r\n\r\nLEVEL: Temple\r\nEND:\r\n";
		var project = new Project("tr2", Open);

		Assert.IsFalse(await project.RemoveAsync("Jungle"));
		Assert.AreEqual(Open, project.Script);
	}

	[TestMethod]
	public async Task Ten_AStatementOverSeveralLines_GoesAsAWhole()
	{
		const string Script = "-- Flow\r\n\r\nJungle = TEN.Flow.Level()\r\n\r\n-- What Lara has.\r\nJungle.objects = {\r\n\tInventoryItem(\"a\", { 1 }), -- { not code\r\n}\r\nJungle.text = [[\r\n}\r\n]]\r\nTEN.Flow.AddLevel(Jungle)\r\n\r\nTEN.Flow.EnableLaraInTitle(true)\r\n";
		const string Language = "local strings =\r\n{\r\n\tJungle = { \"Jungle\",\r\n\t\t\"Dschungel\" },\r\n\tother = { \"Other\" }\r\n}\r\nTEN.Flow.SetStrings(strings)\r\n";
		var project = new Project("ten", Script, Language);

		Assert.IsTrue(await project.RemoveAsync("Jungle"));
		Assert.AreEqual("-- Flow\r\n\r\nTEN.Flow.EnableLaraInTitle(true)\r\n", project.Script);
		Assert.AreEqual("local strings =\r\n{\r\n\tother = { \"Other\" }\r\n}\r\nTEN.Flow.SetStrings(strings)\r\n", project.Language);
	}

	[TestMethod]
	public async Task Ten_StatementsBetweenOtherCode_GoOneByOne()
	{
		const string Script = "Jungle = TEN.Flow.Level()\r\nTitle = TEN.Flow.Level()\r\nJungle.horizon1.enabled = true\r\nTitle.ambientTrack = \"1\"\r\nTEN.Flow.AddLevel(Title)\r\nTEN.Flow.AddLevel(Jungle)";
		var project = new Project("ten", Script, TenLanguage);

		Assert.IsTrue(await project.RemoveAsync("Jungle"));
		Assert.AreEqual("Title = TEN.Flow.Level()\r\nTitle.ambientTrack = \"1\"\r\nTEN.Flow.AddLevel(Title)", project.Script);
	}

	[TestMethod]
	[DataRow("Title.next = Jungle\r\n")]
	[DataRow("for _, level in ipairs({ Jungle }) do level.fog = 1 end\r\n")]
	[DataRow("Jungle.a = 1; Title.b = 2\r\n")]
	[DataRow("Jungle.a = 1 Title.b = 2\r\n")]
	[DataRow("Jungle.OnStart = function()\r\n\tprint(1)\r\nend\r\n")]
	public async Task Ten_ALevelThatOtherCodeUses_IsLeftAlone(string code)
	{
		var project = new Project("ten", Ten + code, TenLanguage);

		Assert.IsFalse(await project.RemoveAsync("Jungle"));
		Assert.AreEqual(Ten + code, project.Script);
		Assert.AreEqual(TenLanguage, project.Language);
	}

	[TestMethod]
	public async Task Ten_AStringThatAnotherLevelUses_Stays()
	{
		var project = new Project("ten", Ten + "Jungle2.nameKey = \"Jungle\"\r\n", TenLanguage);

		Assert.IsTrue(await project.RemoveAsync("Jungle"));
		Assert.AreEqual("-- Flow\r\nJungle2.nameKey = \"Jungle\"\r\n", project.Script);
		Assert.AreEqual(TenLanguage, project.Language);
	}

	[TestMethod]
	public async Task Trx_ALastEntryWithoutAComma_TakesTheCommaBeforeIt()
	{
		const string Flow = "{\n  \"levels\": [\n    {\"path\": \"a.tr2\", \"title\": \"A\"},\n    // Level 1: B\n    {\"path\": \"b.tr2\", \"title\": \"B\"}\n  ]\n}\n";
		var project = new Project("trx", Flow);

		Assert.IsTrue(await project.RemoveAsync("B"));
		Assert.AreEqual("{\n  \"levels\": [\n    {\"path\": \"a.tr2\", \"title\": \"A\"}\n  ]\n}\n", project.Script);
	}

	[TestMethod]
	public async Task Trx_EntriesOnOneLine_LoseOnlyTheirOwnText()
	{
		var project = new Project("trx", "{\"levels\": [{\"title\": \"A\"}, {\"title\": \"B\"}, {\"title\": \"C\"}]}");

		Assert.IsTrue(await project.RemoveAsync("B"));
		Assert.IsTrue(await project.RemoveAsync("C"));
		Assert.AreEqual("{\"levels\":[{\"title\":\"A\"}]}", project.Script.Replace(" ", string.Empty, StringComparison.Ordinal));
	}

	[TestMethod]
	public async Task Trx_ANameThatSeveralLevelsHave_OrTitlesOfAnotherCount_ChangeNothing()
	{
		Assert.IsFalse(await new Project("trx", "{\"levels\": [{\"title\": \"A\"}, {\"title\": \"A\"}]}").RemoveAsync("A"));
		Assert.IsFalse(await new Project("trx", Trx, null, "{\"levels\": [{\"title\": \"Great Wall\"}, {\"title\": \"B\"}]}").RemoveAsync("Great Wall"));
	}

	[TestMethod]
	public async Task Trx_ATitleCountsBeforeAnOldComment()
	{
		var project = new Project("trx", "{\n\"levels\": [\n// Level 0: B\n{\"path\": \"a.tr2\"},\n// Level 1: A\n{\"path\": \"b.tr2\"},\n]\n}\n", null, "{\n\"levels\": [\n{\"title\": \"A\"},\n{\"title\": \"B\"},\n]\n}\n");

		Assert.IsTrue(await project.RemoveAsync("A"));
		Assert.AreEqual("{\n\"levels\": [\n// Level 1: A\n{\"path\": \"b.tr2\"},\n]\n}\n", project.Script, "A renamed level keeps its old comment, and the title says which level it is.");
		Assert.AreEqual("{\n\"levels\": [\n{\"title\": \"B\"},\n]\n}\n", project.Strings);
	}
}
