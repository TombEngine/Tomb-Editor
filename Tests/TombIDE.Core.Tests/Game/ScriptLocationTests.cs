using System.IO.Compression;
using System.Text;
using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Tests.Support;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// Where the link of a slot to its script puts the caret (owner decision 2026-11-29): at the name of the picture when the script names it, otherwise where the name would be added.
/// </summary>
[TestClass]
public class ScriptLocationTests
{
	private static ScriptReferenceLocator Locator(string engine, string slot)
		=> (ScriptReferenceLocator)EngineCatalog.BuiltIn.Get(engine).Images.Find(slot)!.Locator;

	private static string ReadEntry(string archive, string entry)
	{
		using ZipArchive zip = ZipFile.OpenRead(Path.Combine(RepositoryResources.TemplatesDirectory, archive));
		using var reader = new StreamReader(zip.GetEntry(entry)!.Open(), Encoding.UTF8);

		return reader.ReadToEnd();
	}

	private static string LineOf(string text, ScriptLocation location)
		=> text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')[location.Line];

	[TestMethod]
	public void ALocationCountsLinesAndColumnsFromZeroWhateverTheLineEndings()
	{
		const string text = "one\r\ntwo\nthree";

		Assert.AreEqual(new ScriptLocation("a", 0, 0), ScriptLocation.At("a", text, 0));
		Assert.AreEqual(new ScriptLocation("a", 0, 3), ScriptLocation.At("a", text, 3), "Before the line break.");
		Assert.AreEqual(new ScriptLocation("a", 1, 0), ScriptLocation.At("a", text, 5), "After the carriage return and the line feed.");
		Assert.AreEqual(new ScriptLocation("a", 1, 2), ScriptLocation.At("a", text, 7));
		Assert.AreEqual(new ScriptLocation("a", 2, 5), ScriptLocation.At("a", text, text.Length));
		Assert.AreEqual(new ScriptLocation("a", 2, 5), ScriptLocation.At("a", text, 999), "Beyond the end is the end.");
		Assert.AreEqual(new ScriptLocation("a", 0, 0), ScriptLocation.At("a", text, -4));
	}

	[TestMethod]
	[DataRow(EngineIds.Tr1x, "Presets/TR1.zip", "Engine/cfg/tr1/gameflow.json5", "legal-screen", "legal.webp")]
	[DataRow(EngineIds.Tr1x, "Presets/TR1.zip", "Engine/cfg/tr1/gameflow.json5", "menu-image", "title.webp")]
	[DataRow(EngineIds.Tr2x, "Presets/TR2X.zip", "Engine/cfg/tr2/gameflow.json5", "legal-screen", "legal_eu.webp")]
	public void InAGameFlowFileTheCaretIsAtTheNameOfThePictureInItsQuotes(string engine, string archive, string entry, string slot, string name)
	{
		string text = ReadEntry(archive, entry);

		int? offset = ScriptReferenceEditor.Locate(text, Locator(engine, slot));

		Assert.IsNotNull(offset);

		ScriptLocation location = ScriptLocation.At("gameflow.json5", text, offset.Value);

		Assert.IsTrue(LineOf(text, location)[location.Column..].StartsWith(name, StringComparison.Ordinal), "The caret is on the first character of the name: " + LineOf(text, location));
		Assert.AreEqual('"', LineOf(text, location)[location.Column - 1], "Inside the opening quote.");
	}

	[TestMethod]
	public void InGameflowLuaTheCaretIsAtTheNameOfTheIntroImageAndOfTheLoadScreenOfTheTitle()
	{
		string text = ReadEntry("Presets/TEN.zip", "Engine/Scripts/Gameflow.lua");

		foreach ((string slot, string name) in new[] { ("intro-image", "Screens"), ("title-loading-screen", "Screens") })
		{
			int? offset = ScriptReferenceEditor.Locate(text, Locator(EngineIds.Ten, slot));

			Assert.IsNotNull(offset, slot);

			ScriptLocation location = ScriptLocation.At("Gameflow.lua", text, offset.Value);
			string line = LineOf(text, location);

			Assert.IsTrue(line[location.Column..].StartsWith(name, StringComparison.Ordinal), slot + ": " + line);
			Assert.IsTrue(line.Contains(slot == "intro-image" ? "SetIntroImagePath" : "loadScreenFile", StringComparison.Ordinal), slot + ": " + line);
		}
	}

	[TestMethod]
	public void ASlotThatTheScriptDoesNotNameYetPutsTheCaretWhereTheNameWouldBeAdded()
	{
		const string text = "-- Levels of the game.\r\n-- Title is the first.\r\n\r\nFlow.SetTotalSecretCount(5)\r\n";
		ScriptReferenceLocator locator = Locator(EngineIds.Ten, "intro-image");

		int? offset = ScriptReferenceEditor.Locate(text, locator);
		IReadOnlyList<ScriptTextEdit>? edits = ScriptReferenceEditor.Compute(text, locator, null, "x");

		Assert.AreEqual(edits![0].Offset, offset, "It is where the edit that adds the name goes.");
		Assert.AreEqual(new ScriptLocation("Gameflow.lua", 3, 0), ScriptLocation.At("Gameflow.lua", text, offset!.Value), "Before the first statement, after the comment that opens the file.");

		// A game flow file with no entry for the menu image: the property would be the first of the object.
		const string json = "{\n    \"title\": {},\n}";

		offset = ScriptReferenceEditor.Locate(json, Locator(EngineIds.Tr1x, "menu-image"));

		Assert.AreEqual(1, offset, "Right after the opening brace.");
	}

	[TestMethod]
	public void AScriptWithNeitherTheNameNorAPlaceForItHasNoPlace()
	{
		Assert.IsNull(ScriptReferenceEditor.Locate("this is { not json", Locator(EngineIds.Tr1x, "menu-image")));
		Assert.IsNull(ScriptReferenceEditor.Locate("[1, 2]", Locator(EngineIds.Tr1x, "menu-image")));
		Assert.IsNull(ScriptReferenceEditor.Locate("title = 1", Locator(EngineIds.Ten, "title-loading-screen")), "No level is made there, so there is no place to add the load screen.");
	}
}
