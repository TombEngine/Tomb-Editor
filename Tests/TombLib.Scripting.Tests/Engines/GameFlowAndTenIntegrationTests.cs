using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using TombLib.Scripting.Engines.Integration;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Tests.Engines;

/// <summary>
/// The GameFlow (TR2, TR3) and Tomb Engine integrations: register, rename and check a level, with the text and the files that earlier TombIDE releases
/// produced for the same inputs (golden files, taken from the script generator of the develop branch).
/// </summary>
[TestClass]
public class GameFlowAndTenIntegrationTests
{
	private const string GameFlowPath = @"C:\Project\Script\Script.txt";
	private const string TenScriptPath = @"C:\Project\Scripts\Gameflow.lua";
	private const string TenLanguagePath = @"C:\Project\Scripts\Strings.lua";
	private const string TenLevelPath = @"C:\Project\Scripts\Levels\MyLevel.lua";

	private const string GameFlow = "OPTIONS:\r\n\tGAME: TR3\r\nEND:\r\n\r\nLEVEL: Jungle\r\n\tTRACK: 1\r\nEND:\r\n";

	private const string TenScript = "-- Flow\r\n\r\nTEN.Flow.AddLevel(Jungle)\r\n";
	private const string TenLanguage = "local strings =\r\n{\r\n\tJungle = { \"Jungle\" },\r\n}\r\n\r\nTEN.Flow.SetStrings(strings)\r\n";

	private static readonly LevelRegistration s_level = new("My Level", "MyLevel", 5, true);

	private static string Golden(string name)
		=> File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Engines", "Golden", name));

	private static ScriptWorkspace Workspace(string id, string root, string script, string? language = null)
		=> new(@"C:\Project", root, @"C:\Project\Engine", new ScriptEngineProfile(new(id), [], [], [], [], null), new ScriptResourceLocator(AppContext.BaseDirectory))
		{
			MainScriptFile = script,
			DefaultLanguageFile = language
		};

	private sealed class Files(Dictionary<string, string> texts) : IDocumentSnapshotSource
	{
		public Task<ITextSnapshot?> GetSnapshotAsync(string filePath, CancellationToken cancellationToken = default)
			=> Task.FromResult<ITextSnapshot?>(texts.TryGetValue(filePath, out string? text) ? new StringTextSnapshot(text) : null);
	}

	private static string ApplyTo(string text, WorkspaceEdit edit, string path)
	{
		TextDocumentEdit? documentEdit = edit.DocumentEdits.SingleOrDefault(candidate => string.Equals(candidate.DocumentUri.LocalPath, path, StringComparison.OrdinalIgnoreCase));

		if (documentEdit is null)
			return text;

		var snapshot = new StringTextSnapshot(text);

		foreach (TextEdit textEdit in documentEdit.TextEdits.OrderByDescending(static candidate => candidate.Range.Start.Line).ThenByDescending(static candidate => candidate.Range.Start.Character))
		{
			int start = snapshot.GetLineByNumber(textEdit.Range.Start.Line + 1).Offset + textEdit.Range.Start.Character;
			int end = snapshot.GetLineByNumber(textEdit.Range.End.Line + 1).Offset + textEdit.Range.End.Character;

			text = text[..start] + textEdit.NewText + text[end..];
		}

		return text;
	}

	private static IEngineScriptIntegration Create(ScriptIntegrationId id, ScriptWorkspace workspace, Dictionary<string, string> texts)
		=> ScriptIntegrationRegistry.Create(id, workspace, new Files(texts)) ?? throw new InvalidOperationException("No integration " + id);

	[TestMethod]
	[DataRow("tr2", "tr2-level-block.txt")]
	[DataRow("tr3", "tr3-level-block.txt")]
	public async Task GameFlow_Register_AppendsTheBlockOfEarlierReleases_ToTheScriptOnly(string id, string golden)
	{
		var texts = new Dictionary<string, string> { [GameFlowPath] = GameFlow };
		IEngineScriptIntegration integration = Create(new(id), Workspace(id, @"C:\Project\Script", GameFlowPath, @"C:\Project\Script\English.txt"), texts);

		WorkspaceEdit edit = await integration.RegisterLevelAsync(s_level, CancellationToken.None);

		Assert.AreEqual(1, edit.DocumentEdits.Count, "Only the script is edited; the language file is not touched.");
		Assert.IsFalse(edit.HasResourceOperations);
		Assert.AreEqual(GameFlow + Environment.NewLine + Golden(golden) + Environment.NewLine, ApplyTo(GameFlow, edit, GameFlowPath));
	}

	[TestMethod]
	public async Task GameFlow_Status_FollowsTheLevelLine_AndRenameChangesThatLineOnly()
	{
		var texts = new Dictionary<string, string> { [GameFlowPath] = GameFlow };
		IEngineScriptIntegration integration = Create(new("tr3"), Workspace("tr3", @"C:\Project\Script", GameFlowPath), texts);

		Assert.AreEqual(new LevelScriptStatus(true, true), await integration.GetLevelStatusAsync("Jungle", CancellationToken.None));
		Assert.AreEqual(new LevelScriptStatus(false, false), await integration.GetLevelStatusAsync("Caves", CancellationToken.None));

		WorkspaceEdit edit = await integration.RenameLevelAsync("Jungle", "Deep Jungle", CancellationToken.None);

		Assert.AreEqual(GameFlow.Replace("LEVEL: Jungle", "LEVEL: Deep Jungle", StringComparison.Ordinal), ApplyTo(GameFlow, edit, GameFlowPath));
		Assert.AreEqual(0, (await integration.RenameLevelAsync("Missing", "X", CancellationToken.None)).Changes.Count);
	}

	[TestMethod]
	public async Task GameFlow_WithoutAScriptFile_HasNothingToEdit()
	{
		IEngineScriptIntegration integration = Create(new("tr2"), Workspace("tr2", @"C:\Project\Script", GameFlowPath), []);

		Assert.AreEqual(0, (await integration.RegisterLevelAsync(s_level, CancellationToken.None)).Changes.Count);
		Assert.AreEqual(new LevelScriptStatus(false, false), await integration.GetLevelStatusAsync("Jungle", CancellationToken.None));
	}

	[TestMethod]
	public async Task Ten_Register_WritesTheThreeTextsAndTheFileOfEarlierReleases_InOneEdit()
	{
		var texts = new Dictionary<string, string> { [TenScriptPath] = TenScript, [TenLanguagePath] = TenLanguage };
		IEngineScriptIntegration integration = Create(new("ten"), Workspace("ten", @"C:\Project\Scripts", TenScriptPath, TenLanguagePath), texts);

		WorkspaceEdit edit = await integration.RegisterLevelAsync(s_level, CancellationToken.None);

		Assert.AreEqual(TenScript + Environment.NewLine + Golden("ten-gameflow-block.lua") + Environment.NewLine, ApplyTo(TenScript, edit, TenScriptPath));

		string language = ApplyTo(TenLanguage, edit, TenLanguagePath);

		StringAssert.Contains(language, Golden("ten-language-entry.lua"));
		Assert.IsTrue(language.IndexOf("MyLevel", StringComparison.Ordinal) < language.IndexOf("TEN.Flow.SetStrings", StringComparison.Ordinal), "The entry is inside the strings table.");

		// The Lua file of the level: created and filled in the same edit.
		Assert.IsTrue(edit.HasResourceOperations);
		Assert.IsTrue(edit.Changes.OfType<CreateFile>().Single().DocumentUri.LocalPath!.Equals(TenLevelPath, StringComparison.OrdinalIgnoreCase));
		Assert.AreEqual(Golden("ten-level-file.lua"), ApplyTo(string.Empty, edit, TenLevelPath));
	}

	[TestMethod]
	public async Task Ten_Register_LeavesAnExistingLevelFileAlone_AndRefusesANameWithAPath()
	{
		var texts = new Dictionary<string, string> { [TenScriptPath] = TenScript, [TenLanguagePath] = TenLanguage, [TenLevelPath] = "-- mine\r\n" };
		IEngineScriptIntegration integration = Create(new("ten"), Workspace("ten", @"C:\Project\Scripts", TenScriptPath, TenLanguagePath), texts);

		WorkspaceEdit existing = await integration.RegisterLevelAsync(s_level, CancellationToken.None);

		Assert.IsFalse(existing.HasResourceOperations, "A file that exists is not overwritten.");

		WorkspaceEdit outside = await integration.RegisterLevelAsync(new LevelRegistration("Evil", @"..\..\Evil", 1, false), CancellationToken.None);

		Assert.IsFalse(outside.HasResourceOperations, "A generated file stays below the script folder.");
	}

	[TestMethod]
	public async Task Ten_Status_AsksTheLuaLibrary_AndRenameChangesTheQuotedNameOfTheStringsFileOnly()
	{
		var texts = new Dictionary<string, string> { [TenScriptPath] = TenScript, [TenLanguagePath] = TenLanguage };
		IEngineScriptIntegration integration = Create(new("ten"), Workspace("ten", @"C:\Project\Scripts", TenScriptPath, TenLanguagePath), texts);

		Assert.AreEqual(new LevelScriptStatus(true, true), await integration.GetLevelStatusAsync("Jungle", CancellationToken.None));
		Assert.AreEqual(new LevelScriptStatus(false, false), await integration.GetLevelStatusAsync("Caves", CancellationToken.None));

		WorkspaceEdit edit = await integration.RenameLevelAsync("Jungle", "Deep \"Jungle\"", CancellationToken.None);

		Assert.AreEqual(1, edit.DocumentEdits.Count);
		Assert.AreEqual(TenLanguage.Replace("{ \"Jungle\" }", "{ \"Deep \\\"Jungle\\\"\" }", StringComparison.Ordinal), ApplyTo(TenLanguage, edit, TenLanguagePath), "Only the quoted name changes; the key stays.");
	}

	[TestMethod]
	public void EveryIntegrationOfTheBundledProfiles_IsInTheRegistry()
	{
		foreach (string profile in new[] { "tr2", "tr3", "tr4", "trng", "ten", "trx" })
		{
			ScriptIntegrationId id = new(profile);

			CollectionAssert.Contains(ScriptIntegrationRegistry.BuiltInIds.ToArray(), id, profile);
			Assert.IsNotNull(ScriptIntegrationRegistry.Create(id, Workspace(profile, @"C:\Project\Script", GameFlowPath), new Files([])), profile);
		}
	}
}
