using System.IO.Compression;
using System.Text;
using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Tests.Support;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// Reading and changing the name of a picture in a game flow file and in a Lua script (plan step 8.2b, decision Q4): on the files that the packages of TombIDE ship, and on scripts that
/// have what a real project has (comments, other quotes, other line endings).
/// </summary>
[TestClass]
public class ScriptReferenceTests
{
	private static GameflowJsonPathLocator Json(string engine, string slot)
		=> (GameflowJsonPathLocator)EngineCatalog.BuiltIn.Get(engine).Images.Find(slot)!.Locator;

	private static ScriptReferenceLocator Locator(string engine, string slot)
		=> (ScriptReferenceLocator)EngineCatalog.BuiltIn.Get(engine).Images.Find(slot)!.Locator;

	private static string ReadEntry(string archive, string entry)
	{
		using ZipArchive zip = ZipFile.OpenRead(Path.Combine(RepositoryResources.TemplatesDirectory, archive));
		using var reader = new StreamReader(zip.GetEntry(entry)!.Open(), Encoding.UTF8);

		return reader.ReadToEnd();
	}

	[TestMethod]
	[DataRow(EngineIds.Tr1x, "Presets/TR1.zip", "Engine/cfg/tr1/gameflow.json5", "legal.webp", "title.webp")]
	[DataRow(EngineIds.Tr2x, "Presets/TR2X.zip", "Engine/cfg/tr2/gameflow.json5", "legal_eu.webp", "title_eu.webp")]
	[DataRow(EngineIds.Tr3x, "Presets/TR3X.zip", "Engine/cfg/tr3/gameflow.json5", "legal_eu.webp", "title_eu.webp")]
	public void ThePackagesOfTheTrxGamesNameTheLegalScreenAndTheMenuImageInTheirGameFlow(string engine, string archive, string entry, string legal, string menu)
	{
		string text = ReadEntry(archive, entry);

		ScriptReference? legalReference = ScriptReferenceReader.Find(text, Locator(engine, "legal-screen"));
		ScriptReference? menuReference = ScriptReferenceReader.Find(text, Locator(engine, "menu-image"));

		Assert.AreEqual(legal, legalReference?.Value);
		Assert.AreEqual(menu, menuReference?.Value);
		Assert.AreEqual(legal, text.Substring(legalReference!.Start, legalReference.Length));
		Assert.AreEqual('"', legalReference.Quote);
	}

	[TestMethod]
	public void ThePackageOfTheTombEngineNamesTheIntroImageAndTheLoadScreenOfTheTitleInGameflowLua()
	{
		string text = ReadEntry("Presets/TEN.zip", "Engine/Scripts/Gameflow.lua");

		ScriptReference? intro = ScriptReferenceReader.Find(text, Locator(EngineIds.Ten, "intro-image"));
		ScriptReference? title = ScriptReferenceReader.Find(text, Locator(EngineIds.Ten, "title-loading-screen"));

		Assert.AreEqual(@"Screens\intro.jpg", intro?.Value, "The doubled backslash of the script is one backslash of the name.");
		Assert.AreEqual(@"Screens\main.png", title?.Value);
		Assert.AreEqual(@"Screens\\main.png", text.Substring(title!.Start, title.Length));
	}

	[TestMethod]
	public void AReplacementIsMadeInsideTheQuotesAndNothingElseChanges()
	{
		string text = ReadEntry("Presets/TR2X.zip", "Engine/cfg/tr2/gameflow.json5");

		IReadOnlyList<ScriptTextEdit>? edits = ScriptReferenceEditor.Compute(text, Locator(EngineIds.Tr2x, "legal-screen"), "legal_eu.webp", "legal_eu.png");

		Assert.IsNotNull(edits);
		Assert.AreEqual(1, edits.Count);

		string changed = ScriptReferenceEditor.Apply(text, edits);

		Assert.AreEqual(text.Replace("\"path\": \"legal_eu.webp\"", "\"path\": \"legal_eu.png\""), changed, "Every other byte, the comments and the layout included, stays.");
		Assert.AreEqual("legal_eu.png", ScriptReferenceReader.Find(changed, Locator(EngineIds.Tr2x, "legal-screen"))?.Value);
		Assert.AreEqual("title_eu.webp", ScriptReferenceReader.Find(changed, Locator(EngineIds.Tr2x, "menu-image"))?.Value, "The other picture is not touched.");
	}

	[TestMethod]
	public void ANameThatIsAlreadyTheNewNameIsNothingToDoAndAnotherNameThanExpectedIsRefused()
	{
		string text = ReadEntry("Presets/TR1.zip", "Engine/cfg/tr1/gameflow.json5");
		ScriptReferenceLocator locator = Locator(EngineIds.Tr1x, "menu-image");

		Assert.AreEqual(0, ScriptReferenceEditor.Compute(text, locator, "title.webp", "title.webp")!.Count);
		Assert.AreEqual(0, ScriptReferenceEditor.Compute(text, locator, "something.png", "title.webp")!.Count, "It says what it should already.");
		Assert.IsNull(ScriptReferenceEditor.Compute(text, locator, "something.png", "other.png"), "It names another picture than the change expects: someone changed it meanwhile.");
		Assert.IsNull(ScriptReferenceEditor.Compute(text, locator, null, "other.png"), "It names one, so a name cannot be added.");
	}

	[TestMethod]
	public void AMenuImageThatTheGameFlowLacksIsAddedAsTheFirstPropertyWithTheIndentOfTheOthers()
	{
		const string text = "{\r\n    // A comment.\r\n    \"engine\": 1,\r\n    \"name\": \"Custom\",\r\n}\r\n";
		ScriptReferenceLocator locator = Locator(EngineIds.Tr1x, "menu-image");

		IReadOnlyList<ScriptTextEdit>? edits = ScriptReferenceEditor.Compute(text, locator, null, "menu.png");

		Assert.IsNotNull(edits);

		string changed = ScriptReferenceEditor.Apply(text, edits);

		Assert.AreEqual("{\r\n    \"main_menu_picture\": \"menu.png\",\r\n    // A comment.\r\n    \"engine\": 1,\r\n    \"name\": \"Custom\",\r\n}\r\n", changed);
		Assert.AreEqual("menu.png", ScriptReferenceReader.Find(changed, locator)?.Value);

		// Taking it back removes the line that was added.
		IReadOnlyList<ScriptTextEdit>? removal = ScriptReferenceEditor.Compute(changed, locator, "menu.png", null);

		Assert.AreEqual(text, ScriptReferenceEditor.Apply(changed, removal!));
	}

	[TestMethod]
	public void AMenuImageIsAddedToAnEmptyGameFlowToo()
	{
		ScriptReferenceLocator locator = Locator(EngineIds.Tr1x, "menu-image");

		IReadOnlyList<ScriptTextEdit>? edits = ScriptReferenceEditor.Compute("{}", locator, null, "menu.webp");

		Assert.AreEqual("{\n    \"main_menu_picture\": \"menu.webp\"\n}", ScriptReferenceEditor.Apply("{}", edits!));
	}

	[TestMethod]
	public void ALegalStepThatTheGameFlowLacksCannotBeAdded()
	{
		const string text = "{ \"title\": { \"sequence\": [ { \"type\": \"exit_to_title\" } ] } }";

		Assert.IsNull(ScriptReferenceReader.Find(text, Locator(EngineIds.Tr1x, "legal-screen")));
		Assert.IsNull(ScriptReferenceEditor.Compute(text, Locator(EngineIds.Tr1x, "legal-screen"), null, "legal.png"), "A step in a list is the game's business.");
	}

	[TestMethod]
	public void TheFilterOfAPathSelectsTheStepThatHasTheValues()
	{
		const string text = """
			{
				"title": {
					"sequence": [
						{ "type": "display_picture", "path": "credits.webp", "legal": false },
						{ "type": "display_picture", 'path': 'legal.webp', "legal": true, },
						{ "type": "exit_to_title" },
					],
				},
			}
			""";

		ScriptReference? reference = ScriptReferenceReader.Find(text, Locator(EngineIds.Tr1x, "legal-screen"));

		Assert.AreEqual("legal.webp", reference?.Value);
		Assert.AreEqual('\'', reference?.Quote, "The quote of the string is kept when it is changed.");

		string changed = ScriptReferenceEditor.Apply(text, ScriptReferenceEditor.Compute(text, Locator(EngineIds.Tr1x, "legal-screen"), "legal.webp", "it's.png")!);

		StringAssert.Contains(changed, "'path': 'it\\'s.png'");
		Assert.AreEqual("it's.png", ScriptReferenceReader.Find(changed, Locator(EngineIds.Tr1x, "legal-screen"))?.Value);
		StringAssert.Contains(changed, "\"credits.webp\"");
	}

	[TestMethod]
	public void AGameFlowThatIsNotJsonNamesNothing()
	{
		Assert.IsNull(ScriptReferenceReader.Find("this is { not json", Locator(EngineIds.Tr1x, "legal-screen")));
		Assert.IsNull(ScriptReferenceReader.Find("[1, 2]", Locator(EngineIds.Tr1x, "menu-image")));
		Assert.IsNull(ScriptReferenceReader.Find(string.Empty, Locator(EngineIds.Tr1x, "menu-image")));
		Assert.IsNull(ScriptReferenceEditor.Compute("this is { not json", Locator(EngineIds.Tr1x, "menu-image"), null, "x.png"));
	}

	[TestMethod]
	public void ACallThatIsInACommentIsNotTheCall()
	{
		const string text = "-- Flow.SetIntroImagePath(\"Screens\\\\old.jpg\")\n--[[ Flow.SetIntroImagePath(\"Screens\\\\older.jpg\") ]]\nFlow.SetIntroImagePath(\"Screens\\\\intro.jpg\")\n";

		ScriptReference? reference = ScriptReferenceReader.Find(text, Locator(EngineIds.Ten, "intro-image"));

		Assert.AreEqual(@"Screens\intro.jpg", reference?.Value);
	}

	[TestMethod]
	public void ALuaNameIsReplacedWithItsBackslashesDoubledAgain()
	{
		string text = ReadEntry("Presets/TEN.zip", "Engine/Scripts/Gameflow.lua");
		ScriptReferenceLocator locator = Locator(EngineIds.Ten, "title-loading-screen");

		IReadOnlyList<ScriptTextEdit>? edits = ScriptReferenceEditor.Compute(text, locator, @"Screens\main.png", @"Screens\main.jpg");

		string changed = ScriptReferenceEditor.Apply(text, edits!);

		Assert.AreEqual(text.Replace(@"title.loadScreenFile = ""Screens\\main.png""", @"title.loadScreenFile = ""Screens\\main.jpg"""), changed);
		Assert.AreEqual(@"Screens\main.jpg", ScriptReferenceReader.Find(changed, locator)?.Value);
	}

	[TestMethod]
	public void TheLevelThatIsAddedFirstIsTheOneWhenTheScriptNamesItDifferently()
	{
		const string text = "menu = Level.new()\nmenu.loadScreenFile = \"Screens\\\\menu.png\"\nFlow.AddLevel(menu)\ngame = Level.new()\ngame.loadScreenFile = \"Screens\\\\game.png\"\nFlow.AddLevel(game)\n";

		ScriptReference? reference = ScriptReferenceReader.Find(text, Locator(EngineIds.Ten, "title-loading-screen"));

		Assert.AreEqual(@"Screens\menu.png", reference?.Value);
	}

	[TestMethod]
	public void AnIntroImageThatTheScriptLacksIsAddedAfterTheCommentThatOpensTheFileAndTakenBackAgain()
	{
		const string text = "-- Levels of the game.\r\n-- Title is the first.\r\n\r\nFlow.SetTotalSecretCount(5)\r\n";
		ScriptReferenceLocator locator = Locator(EngineIds.Ten, "intro-image");

		IReadOnlyList<ScriptTextEdit>? edits = ScriptReferenceEditor.Compute(text, locator, null, @"Screens\intro.png");

		string changed = ScriptReferenceEditor.Apply(text, edits!);

		Assert.AreEqual("-- Levels of the game.\r\n-- Title is the first.\r\n\r\nFlow.SetIntroImagePath(\"Screens\\\\intro.png\")\r\nFlow.SetTotalSecretCount(5)\r\n", changed);
		Assert.AreEqual(@"Screens\intro.png", ScriptReferenceReader.Find(changed, locator)?.Value);

		IReadOnlyList<ScriptTextEdit>? removal = ScriptReferenceEditor.Compute(changed, locator, @"Screens\intro.png", null);

		Assert.AreEqual(text, ScriptReferenceEditor.Apply(changed, removal!));
	}

	[TestMethod]
	public void ALoadScreenOfTheTitleThatTheScriptLacksIsAddedBelowTheLineThatCreatesTheLevel()
	{
		const string text = "title = Level.new()\ntitle.levelFile = \"Data\\\\title.ten\"\nFlow.AddLevel(title)\n";
		ScriptReferenceLocator locator = Locator(EngineIds.Ten, "title-loading-screen");

		IReadOnlyList<ScriptTextEdit>? edits = ScriptReferenceEditor.Compute(text, locator, null, @"Screens\main.png");

		string changed = ScriptReferenceEditor.Apply(text, edits!);

		Assert.AreEqual("title = Level.new()\ntitle.loadScreenFile = \"Screens\\\\main.png\"\ntitle.levelFile = \"Data\\\\title.ten\"\nFlow.AddLevel(title)\n", changed);
		Assert.AreEqual(@"Screens\main.png", ScriptReferenceReader.Find(changed, locator)?.Value);
		Assert.IsNull(ScriptReferenceEditor.Compute("Flow.AddLevel(title)\n", locator, null, @"Screens\main.png"), "A level that is never created has no place for the name.");
	}

	[TestMethod]
	public void AFileChangerChangesTheFileAtomicallyAndKeepsItsBomAndItsLineEndings()
	{
		string folder = Path.Combine(Path.GetTempPath(), "tombide-script-" + Guid.NewGuid().ToString("N"));

		_ = Directory.CreateDirectory(folder);

		try
		{
			string file = Path.Combine(folder, "gameflow.json5");
			byte[] bom = [0xEF, 0xBB, 0xBF];

			File.WriteAllBytes(file, [.. bom, .. Encoding.UTF8.GetBytes("{\r\n    \"main_menu_picture\": \"title.webp\",\r\n}\r\n")]);

			var changer = new FileScriptReferenceChanger();
			ScriptReferenceLocator locator = Locator(EngineIds.Tr1x, "menu-image");

			Assert.IsTrue(changer.ChangeAsync(new ScriptReferenceChange(file, locator, "title.webp", "title.png")).GetAwaiter().GetResult());

			byte[] written = File.ReadAllBytes(file);

			CollectionAssert.AreEqual(bom, written[..3]);
			Assert.AreEqual("{\r\n    \"main_menu_picture\": \"title.png\",\r\n}\r\n", Encoding.UTF8.GetString(written, 3, written.Length - 3));

			Assert.IsFalse(changer.ChangeAsync(new ScriptReferenceChange(file, locator, "title.webp", "other.png")).GetAwaiter().GetResult(), "It names title.png now.");
			Assert.IsFalse(changer.ChangeAsync(new ScriptReferenceChange(Path.Combine(folder, "missing.json5"), locator, "a", "b")).GetAwaiter().GetResult());
			Assert.AreEqual(1, Directory.GetFiles(folder).Length, "No staged file stays behind.");
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	}

	[TestMethod]
	public async Task AFileChangerLeavesAScriptThatIsNotUtf8AloneAndKeepsTheCharactersOfOneThatIs()
	{
		string folder = Path.Combine(Path.GetTempPath(), "tombide-script-" + Guid.NewGuid().ToString("N"));

		_ = Directory.CreateDirectory(folder);

		try
		{
			var changer = new FileScriptReferenceChanger();
			ScriptReferenceLocator locator = Locator(EngineIds.Tr1x, "menu-image");
			string ansi = Path.Combine(folder, "ansi.json5");
			string utf8 = Path.Combine(folder, "utf8.json5");
			string utf16 = Path.Combine(folder, "utf16.json5");
			string text = "{\r\n    // caf" + (char)0xE9 + " du m" + (char)0xE9 + "tro\r\n    \"main_menu_picture\": \"title.webp\",\r\n}\r\n";

			File.WriteAllText(ansi, text, Encoding.Latin1);
			File.WriteAllText(utf8, text, new UTF8Encoding(false));
			File.WriteAllText(utf16, text, Encoding.Unicode);

			byte[] ansiBefore = File.ReadAllBytes(ansi);
			byte[] utf16Before = File.ReadAllBytes(utf16);

			ImageSlotException latin = await Assert.ThrowsExceptionAsync<ImageSlotException>(() => changer.ChangeAsync(new ScriptReferenceChange(ansi, locator, "title.webp", "title.png")), "A Latin-1 script would lose its accents if it were written back as UTF-8.");
			ImageSlotException wide = await Assert.ThrowsExceptionAsync<ImageSlotException>(() => changer.ChangeAsync(new ScriptReferenceChange(utf16, locator, "title.webp", "title.png")), "A UTF-16 script is not UTF-8 either.");

			Assert.AreEqual(ImageSlotProblem.ScriptEncoding, latin.Problem, "The reason is the encoding, not that the script names another picture.");
			Assert.AreEqual("ansi.json5", latin.Detail);
			Assert.AreEqual(ImageSlotProblem.ScriptEncoding, wide.Problem);
			CollectionAssert.AreEqual(ansiBefore, File.ReadAllBytes(ansi), "The file is as it was.");
			CollectionAssert.AreEqual(utf16Before, File.ReadAllBytes(utf16));

			Assert.IsTrue(await changer.ChangeAsync(new ScriptReferenceChange(utf8, locator, "title.webp", "title.png")));
			Assert.AreEqual(text.Replace("title.webp", "title.png", StringComparison.Ordinal), File.ReadAllText(utf8, new UTF8Encoding(false, true)), "The accents are the same characters.");
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	}
}
