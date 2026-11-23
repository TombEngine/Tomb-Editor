using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Tests.Editing;
using TombLib.Scripting.TRX.Writers;

namespace TombLib.Scripting.Tests.TRX.Writers;

/// <summary>
/// Level registration in a TRX game flow file (owner decision of 2026-11-23, T41): one positional insert, every other byte unchanged, nothing guessed.
/// </summary>
[TestClass]
public class TrxLevelRegistrationTests
{
	private static readonly DocumentUri s_uri = DocumentUri.FromLocalPath(@"C:\Project\Engine\cfg\tr2\gameflow.json5");
	private static readonly LevelRegistration s_level = new("Temple", "temple", 123, false);

	private const string Template =
		"{\n"
		+ "    // NOTE: bad changes to this file may result in crashes.\n"
		+ "    \"engine\": 2,\n"
		+ "    \"name\": \"Custom\",\n"
		+ "\n"
		+ "    \"levels\": [\n"
		+ "        // Level 1: First level\n"
		+ "        {\n"
		+ "            \"path\": \"level1.tr2\",\n"
		+ "            \"music_track\": 29,\n"
		+ "            \"lara_outfit\": \"tr2_classic\",\n"
		+ "            \"sequence\": [\n"
		+ "                {\"type\": \"loop_game\"},\n"
		+ "                {\"type\": \"level_complete\"},\n"
		+ "            ],\n"
		+ "            \"injections\": [],\n"
		+ "        },\n"
		+ "    ],\n"
		+ "\n"
		+ "    \"demos\": [],\n"
		+ "}\n";

	private static TrxRegistrationResult Register(string text, LevelRegistration? level = null)
		=> new TrxScriptWriter().RegisterLevelScript(s_uri, new StringTextSnapshot(text), level ?? s_level);

	// The edit is one insert: one document, one text edit over an empty range; the text it gives is what the original gets between two untouched halves.
	private static string AssertSingleInsert(string original, TrxRegistrationResult result)
	{
		Assert.IsNotNull(result.Edit, result.Failure);

		WorkspaceEdit edit = result.Edit;

		Assert.AreEqual(1, edit.DocumentEdits.Count);
		Assert.IsFalse(edit.HasResourceOperations);
		Assert.AreEqual(1, edit.DocumentEdits[0].TextEdits.Count, "Exactly one edit.");

		TextEdit insert = edit.DocumentEdits[0].TextEdits[0];

		Assert.AreEqual(insert.Range.Start, insert.Range.End, "The edit replaces nothing.");
		Assert.AreEqual(original.Length + insert.NewText.Length, WorkspaceEditText.Apply(original, edit).Length);

		return insert.NewText;
	}

	[TestMethod]
	public void TheTemplate_GetsTheEntryOfTheEngineTemplate_WithTheFormOfItsNeighbour_AndNothingElseChanges()
	{
		TrxRegistrationResult result = Register(Template);

		string inserted = AssertSingleInsert(Template, result);

		// The path of the level with the extension of the neighbour, the music track of the level (the ambient sound id of the user), the outfit, the three steps of
		// the template for a regular level, and no injections: the neighbour gave the indentation, the line endings and the spelling of the path key.
		Assert.AreEqual(
			"\n        // Level 2: Temple\n"
			+ "        {\n"
			+ "            \"path\": \"temple.tr2\",\n"
			+ "            \"music_track\": 123,\n"
			+ "            \"lara_outfit\": \"tr2_classic\",\n"
			+ "            \"sequence\": [\n"
			+ "                {\"type\": \"loop_game\"},\n"
			+ "                {\"type\": \"level_stats\"},\n"
			+ "                {\"type\": \"level_complete\"},\n"
			+ "            ],\n"
			+ "            \"injections\": [],\n"
			+ "        },",
			inserted);
	}

	[TestMethod]
	public void AFinalLevel_WithAnEndingAndInjections_GivesNoneOfThemToTheNewLevel()
	{
		string text = Template
			.Replace("            \"music_track\": 29,\n", "            \"music_track\": 99,\n            \"type\": \"bonus\",\n            \"item_drops\": [{\"object_id\": 5}],\n            \"unobtainable_secrets\": 1,\n", StringComparison.Ordinal)
			.Replace("                {\"type\": \"loop_game\"},\n", "                {\"type\": \"play_fmv\", \"fmv_id\": 3},\n                {\"type\": \"loop_game\"},\n                {\"type\": \"total_stats\", \"background_path\": \"end.webp\"},\n                {\"type\": \"exit_to_title\"},\n", StringComparison.Ordinal)
			.Replace("\"injections\": [],", "\"injections\": [\"data/injections/last_fd.bin\"],", StringComparison.Ordinal);

		string inserted = AssertSingleInsert(text, Register(text));

		foreach (string levelSpecific in new[] { "99", "bonus", "item_drops", "unobtainable", "play_fmv", "total_stats", "exit_to_title", "last_fd.bin", "end.webp" })
			Assert.IsFalse(inserted.Contains(levelSpecific, StringComparison.Ordinal), levelSpecific + " belongs to the last level and must not reach the new one.");

		StringAssert.Contains(inserted, "\"music_track\": 123");
		StringAssert.Contains(inserted, "\"injections\": [],");
	}

	[TestMethod]
	public void ANeighbourThatSpellsThePathAsFile_GetsAFileKey_AndOneWithoutAPathChangesNothing()
	{
		string legacy = Template.Replace("\"path\": \"level1.tr2\"", "\"file\": \"data/level1.tr2\"", StringComparison.Ordinal);

		StringAssert.Contains(AssertSingleInsert(legacy, Register(legacy)), "\"file\": \"data/temple.tr2\"");

		string none = Template.Replace("            \"path\": \"level1.tr2\",\n", string.Empty, StringComparison.Ordinal);
		TrxRegistrationResult result = Register(none);

		Assert.IsNull(result.Edit, "The form cannot be learnt, so nothing is guessed.");
		StringAssert.Contains(result.Failure, "no \"path\"");
	}

	[TestMethod]
	public void AnArrayWithoutATrailingComma_GetsTheCommaOfTheOldLastEntry_InTheSameInsert()
	{
		string text = Template.Replace("        },\n    ],", "        }\n    ],", StringComparison.Ordinal);

		string inserted = AssertSingleInsert(text, Register(text));

		Assert.IsTrue(inserted.StartsWith(",\n", StringComparison.Ordinal), "The comma that the previous entry needs is part of the one insert.");
		Assert.IsTrue(inserted.EndsWith("        }", StringComparison.Ordinal), "The style without a trailing comma is kept: the new entry has none.");
	}

	[TestMethod]
	public void TheLineEndingsOfTheFile_AreUsed_CrlfOrLf()
	{
		string crlf = Template.Replace("\n", "\r\n", StringComparison.Ordinal);

		string inserted = AssertSingleInsert(crlf, Register(crlf));

		Assert.IsFalse(inserted.Replace("\r\n", string.Empty, StringComparison.Ordinal).Contains('\n', StringComparison.Ordinal), "No bare LF in a CRLF file.");
		Assert.IsTrue(inserted.StartsWith("\r\n", StringComparison.Ordinal));
		Assert.IsFalse(AssertSingleInsert(Template, Register(Template)).Contains('\r', StringComparison.Ordinal), "No CR in an LF file.");
	}

	[TestMethod]
	public void TabsAndSpaces_AreCopiedWithTheNeighbour()
	{
		string tabs = Template.Replace("        ", "\t\t", StringComparison.Ordinal).Replace("    ", "\t", StringComparison.Ordinal);

		string inserted = AssertSingleInsert(tabs, Register(tabs));

		StringAssert.Contains(inserted, "\n\t\t// Level 2: Temple\n\t\t{\n\t\t\t\"path\": \"temple.tr2\"");
		Assert.IsFalse(inserted.Contains("  ", StringComparison.Ordinal), "No spaces came into a file that indents with tabs.");
	}

	[TestMethod]
	public void CommentsInsideAndAfterTheArray_StayWhereTheyAre()
	{
		string text = Template.Replace("\n    ],\n\n", "\n        // the end of the levels\n    ], // after the array\n    /* block */\n\n", StringComparison.Ordinal);

		string inserted = AssertSingleInsert(text, Register(text));

		Assert.IsFalse(inserted.Contains("the end of the levels", StringComparison.Ordinal));

		string changed = WorkspaceEditText.Apply(text, Register(text).Edit);

		StringAssert.Contains(changed, "// the end of the levels\n    ], // after the array\n    /* block */");
	}

	[TestMethod]
	public void ALastEntryWithAComment_OnTheLineOfItsComma_KeepsTheCommentBeforeTheNewEntry()
	{
		string text = Template.Replace("        },\n    ],", "        }, // last\n    ],", StringComparison.Ordinal);

		string changed = WorkspaceEditText.Apply(text, Register(text).Edit);

		StringAssert.Contains(changed, "}, // last\n        // Level 2: Temple");
	}

	[TestMethod]
	public void TheArrayThatClosesOnTheLineOfTheLastComma_KeepsItsBracketAfterTheNewEntry()
	{
		string text = "{ \"engine\": 1, \"levels\": [ { \"path\": \"a.phd\" }, ] }";

		string changed = WorkspaceEditText.Apply(text, Register(text).Edit);

		Assert.IsTrue(changed.StartsWith("{ \"engine\": 1, \"levels\": [ { \"path\": \"a.phd\" },", StringComparison.Ordinal));
		Assert.IsTrue(changed.EndsWith("\n ] }", StringComparison.Ordinal), changed);
		StringAssert.Contains(changed, "\"path\": \"temple.phd\"");
	}

	[TestMethod]
	public void ATitleOfTheNeighbour_IsNotCopied_AndTheFolderOfItsPathIs()
	{
		string text = "{\n  \"engine\": 1,\n  \"levels\": [\n    { \"title\": \"Caves\", \"path\": \"data/caves.phd\" }\n  ]\n}\n";

		string inserted = AssertSingleInsert(text, Register(text));

		Assert.IsFalse(inserted.Contains("title", StringComparison.Ordinal), "A level of the schema has no title.");
		StringAssert.Contains(inserted, "\"path\": \"data/temple.phd\"");
		Assert.IsTrue(inserted.StartsWith(",\n    {\n", StringComparison.Ordinal));
	}

	[TestMethod]
	public void AnEmptyLevelsArray_GetsTheShapeOfTheEngineTemplate_WithAClosingBracketOnItsOwnLine()
	{
		const string Text = "{\n    \"engine\": 3,\n    \"levels\": [],\n}\n";

		string inserted = AssertSingleInsert(Text, Register(Text));

		StringAssert.Contains(inserted, "\"path\": \"temple.tr2\"", "The engine loads a file with its extension.");
		StringAssert.Contains(inserted, "\"music_track\": 123");
		StringAssert.Contains(inserted, "\"lara_outfit\": \"tr3_classic\"");
		StringAssert.Contains(inserted, "{\"type\": \"loop_game\"}");

		// The bracket does not stick to the new entry: it is on its own line at the indentation of the key, still with one insert.
		string changed = WorkspaceEditText.Apply(Text, Register(Text).Edit);

		StringAssert.Contains(changed, "        },\n    ],\n}");
	}

	[TestMethod]
	public void TheEmptyArrayOfTheTr1Template_GetsAPhdPath()
	{
		const string Text = "{\n    \"engine\": 1,\n    \"levels\": [],\n}\n";

		StringAssert.Contains(AssertSingleInsert(Text, Register(Text)), "\"path\": \"temple.phd\"");
	}

	[TestMethod]
	public void AnEmptyArrayInAFileWithoutAnEngineNumber_ChangesNothing()
	{
		TrxRegistrationResult result = Register("{ \"levels\": [] }");

		Assert.IsNull(result.Edit);
		Assert.IsNotNull(result.Failure);
	}

	[TestMethod]
	[DataRow("not json at all")]
	[DataRow("{ \"engine\": 1 }")]
	[DataRow("{ \"levels\": [ { \"path\": \"a\" ")]
	[DataRow("{ \"levels\": [ { \"path\": \"a\" }, ], \"levels\": [] }")]
	[DataRow("{ \"levels\": 5 }")]
	[DataRow("{ \"levels\": [ \"a.phd\" ] }")]
	[DataRow("[ { \"levels\": [] } ]")]
	[DataRow("")]
	public void AFileThatIsNotUnambiguous_ChangesNothing_AndSaysWhy(string text)
	{
		TrxRegistrationResult result = Register(text);

		Assert.IsNull(result.Edit, "Nothing is guessed.");
		Assert.IsFalse(string.IsNullOrWhiteSpace(result.Failure));
	}

	[TestMethod]
	public void TheLevelsKeyInANestedObject_IsNotTheArray()
	{
		const string Text = "{ \"title\": { \"levels\": [ 1 ] }, \"levels\": [ { \"path\": \"a.phd\" } ] }";

		string changed = WorkspaceEditText.Apply(Text, Register(Text).Edit);

		StringAssert.Contains(changed, "\"levels\": [ 1 ]");
		StringAssert.Contains(changed, "\"path\": \"temple.phd\"");
	}

	[TestMethod]
	public void ANameWithAQuote_IsEscaped()
	{
		string inserted = AssertSingleInsert(Template, Register(Template, new LevelRegistration("The \"Big\" Cave", "the \"big\"", 1, false)));

		StringAssert.Contains(inserted, "\"path\": \"the \\\"big\\\".tr2\"");
		StringAssert.Contains(inserted, "// Level 2: The \"Big\" Cave");
	}

	[TestMethod]
	public void SingleQuotesAndBareKeys_AreRead()
	{
		const string Text = "{ engine: 1, 'levels': [ { path: 'a.phd', }, ], }";

		string changed = WorkspaceEditText.Apply(Text, Register(Text).Edit);

		StringAssert.Contains(changed, "temple.phd");
	}
}
