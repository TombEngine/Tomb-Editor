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
/// The TRX script integration (plan T33, T41): what a request does when the game flow file is missing or cannot take the entry (phase 6 review #3).
/// </summary>
[TestClass]
public class TrxScriptIntegrationTests
{
	private const string ScriptPath = @"C:\Project\Engine\cfg\tr2\gameflow.json5";

	private static readonly LevelRegistration s_level = new("Temple", "temple", 29, false);

	private static IEngineScriptIntegration Create(Dictionary<string, string> texts)
	{
		var workspace = new ScriptWorkspace(@"C:\Project", @"C:\Project\Engine\cfg\tr2", @"C:\Project\Engine", new ScriptEngineProfile(new("trx"), [], [], [], [], null), new ScriptResourceLocator(AppContext.BaseDirectory))
		{
			MainScriptFile = ScriptPath
		};

		return ScriptIntegrationRegistry.Create(ScriptIntegrationRegistry.Trx, workspace, new Files(texts)) ?? throw new InvalidOperationException("No TRX integration.");
	}

	[TestMethod]
	public async Task AMissingGameFlowFile_IsAFailureTheUserHearsAbout_NotASilentSuccess()
	{
		IEngineScriptIntegration integration = Create([]);

		InvalidOperationException failure = await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => integration.RegisterLevelAsync(s_level, CancellationToken.None));

		StringAssert.Contains(failure.Message, "gameflow.json5 was not found");
		StringAssert.Contains(failure.Message, "was not added to the script");
	}

	[TestMethod]
	public async Task AFileThatTakesTheEntry_GetsOneEditWithTheMinimalEntry()
	{
		const string Text = "{\n    \"engine\": 2,\n    \"levels\": [\n        {\n            \"path\": \"level1.tr2\",\n            \"music_track\": 3,\n        },\n    ],\n}\n";

		IEngineScriptIntegration integration = Create(new Dictionary<string, string> { [ScriptPath] = Text });

		WorkspaceEdit edit = await integration.RegisterLevelAsync(s_level, CancellationToken.None);

		Assert.AreEqual(1, edit.DocumentEdits.Count);
		StringAssert.Contains(edit.DocumentEdits[0].TextEdits.Single().NewText, "\"music_track\": 29");
		Assert.IsFalse(edit.DocumentEdits[0].TextEdits.Single().NewText.Contains("\"music_track\": 3,", StringComparison.Ordinal));
	}

	private const string StringsPath = @"C:\Project\Engine\cfg\tr2\strings.json5";

	private const string FlowOneLevel = "{\n    \"engine\": 2,\n    \"levels\": [\n        {\n            \"path\": \"level1.tr2\",\n            \"music_track\": 3,\n        },\n    ],\n}\n";

	private const string StringsOneLevel = "{\n    \"levels\": [\n        {\n            \"title\": \"First Level\",\n        },\n    ],\n}\n";

	[TestMethod]
	public async Task Registering_AddsTheTitleToStringsJson5_InTheSameEdit_AtTheSamePosition()
	{
		IEngineScriptIntegration integration = Create(new Dictionary<string, string> { [ScriptPath] = FlowOneLevel, [StringsPath] = StringsOneLevel });

		WorkspaceEdit edit = await integration.RegisterLevelAsync(s_level, CancellationToken.None);

		Assert.AreEqual(2, edit.DocumentEdits.Count, "One edit over the game flow and the titles: one undo step.");

		string titles = WorkspaceEditText.Apply(StringsOneLevel, new WorkspaceEdit([edit.DocumentEdits.Single(static change => change.DocumentUri.LocalPath == StringsPath)]));

		Assert.AreEqual("{\n    \"levels\": [\n        {\n            \"title\": \"First Level\",\n        },\n        {\"title\": \"Temple\"},\n    ],\n}\n", titles);
	}

	[TestMethod]
	public async Task AFolderWithoutStringsJson5_KeepsTheGameFlowEditOnly()
	{
		IEngineScriptIntegration integration = Create(new Dictionary<string, string> { [ScriptPath] = FlowOneLevel });

		WorkspaceEdit edit = await integration.RegisterLevelAsync(s_level, CancellationToken.None);

		Assert.AreEqual(1, edit.DocumentEdits.Count);
	}

	[TestMethod]
	public async Task TitlesThatDoNotMatchTheLevelsByCount_RefuseTheWholeRegistration()
	{
		IEngineScriptIntegration integration = Create(new Dictionary<string, string> { [ScriptPath] = FlowOneLevel, [StringsPath] = "{\n    \"levels\": [],\n}\n" });

		InvalidOperationException failure = await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => integration.RegisterLevelAsync(s_level, CancellationToken.None));

		StringAssert.Contains(failure.Message, "by position");
	}

	[TestMethod]
	public async Task ARename_ChangesTheTitleWhereItLives()
	{
		IEngineScriptIntegration integration = Create(new Dictionary<string, string> { [ScriptPath] = FlowOneLevel, [StringsPath] = StringsOneLevel });

		WorkspaceEdit edit = await integration.RenameLevelAsync("First Level", "Temple", CancellationToken.None);

		Assert.AreEqual(1, edit.DocumentEdits.Count);
		Assert.AreEqual(StringsPath, edit.DocumentEdits[0].DocumentUri.LocalPath);
		StringAssert.Contains(WorkspaceEditText.Apply(StringsOneLevel, edit), "\"title\": \"Temple\"");

		LevelScriptStatus status = await integration.GetLevelStatusAsync("First Level", CancellationToken.None);

		Assert.IsTrue(status.ScriptEntryDefined, "The title in strings.json5 counts as the level being defined.");
	}

	private sealed class Files(Dictionary<string, string> texts) : IDocumentSnapshotSource
	{
		public Task<ITextSnapshot?> GetSnapshotAsync(string filePath, CancellationToken cancellationToken = default)
			=> Task.FromResult<ITextSnapshot?>(texts.TryGetValue(filePath, out string? text) ? new StringTextSnapshot(text) : null);
	}
}
