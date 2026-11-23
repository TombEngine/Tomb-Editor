using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using TombLib.Scripting.Engines.Integration;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;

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

	private sealed class Files(Dictionary<string, string> texts) : IDocumentSnapshotSource
	{
		public Task<ITextSnapshot?> GetSnapshotAsync(string filePath, CancellationToken cancellationToken = default)
			=> Task.FromResult<ITextSnapshot?>(texts.TryGetValue(filePath, out string? text) ? new StringTextSnapshot(text) : null);
	}
}
