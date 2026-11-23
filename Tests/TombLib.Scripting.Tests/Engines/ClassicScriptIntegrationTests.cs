using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.Engines.Integration;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Tests.Engines;

/// <summary>
/// The ClassicScript engine integrations (plan T33, T34): register, rename and check a level, and the TRNG plugin entry and NG string, over open and closed
/// documents, with the text of a level block that the old script generator wrote.
/// </summary>
[TestClass]
public class ClassicScriptIntegrationTests
{
	private const string ScriptPath = @"C:\Project\Script\Script.txt";
	private const string LanguagePath = @"C:\Project\Script\English.txt";

	private const string Script = "[Options]\r\nPlugin= 0, Video, IGNORE\r\n\r\n[Level]\r\nName= Caves\r\nLevel= DATA\\CAVES, 110\r\n";
	private const string Language = "[Strings]\r\nCaves\r\nOther\r\nEMPTY STRING SLOT 5\r\n[PSXStrings]\r\nCaves\r\n";

	private static readonly ScriptWorkspace s_workspace = new(@"C:\Project", @"C:\Project\Script", @"C:\Project\Engine", new ScriptEngineProfile(new("trng"), [], [], [], [], null), new ScriptResourceLocator(AppContext.BaseDirectory))
	{
		MainScriptFile = ScriptPath,
		DefaultLanguageFile = LanguagePath
	};

	private sealed class Files(string? script = Script, string? language = Language) : IDocumentSnapshotSource
	{
		public Dictionary<string, string> Texts { get; } = new(StringComparer.OrdinalIgnoreCase)
		{
			[ScriptPath] = script ?? string.Empty,
			[LanguagePath] = language ?? string.Empty
		};

		public Task<ITextSnapshot?> GetSnapshotAsync(string filePath, CancellationToken cancellationToken = default)
			=> Task.FromResult<ITextSnapshot?>(Texts.TryGetValue(filePath, out string? text) ? new StringTextSnapshot(text) : null);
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

	[TestMethod]
	public void TheLevelBlock_IsWhatTheOldGeneratorWrote()
	{
		string block = ClassicScriptIntegration.CreateLevelBlock(new LevelRegistration("Temple of Doom", "temple", 123, Horizon: true));

		Assert.AreEqual("[Level]\r\nName= Temple of Doom\r\nLevel= DATA\\TEMPLE, 123\r\nLoadCamera= 0, 0, 0, 0, 0, 0, 0\r\nHorizon= ENABLED", block);
		StringAssert.Contains(ClassicScriptIntegration.CreateLevelBlock(new LevelRegistration("A", "a", 1, Horizon: false)), "Horizon= DISABLED");
	}

	[TestMethod]
	public async Task Register_AppendsTheBlockToTheScript_AndTheNameToTheLanguageFile_InOneEdit()
	{
		var files = new Files();
		IEngineScriptIntegration integration = new ClassicScriptIntegration(s_workspace, files);

		WorkspaceEdit edit = await integration.RegisterLevelAsync(new LevelRegistration("Temple", "temple", 123, Horizon: false), CancellationToken.None);

		Assert.AreEqual(2, edit.DocumentEdits.Count, "One request edits both files.");

		string script = ApplyTo(Script, edit, ScriptPath);
		string language = ApplyTo(Language, edit, LanguagePath);

		Assert.AreEqual(Script + "\r\n[Level]\r\nName= Temple\r\nLevel= DATA\\TEMPLE, 123\r\nLoadCamera= 0, 0, 0, 0, 0, 0, 0\r\nHorizon= DISABLED\r\n", script);
		StringAssert.Contains(language, "Temple");
		Assert.IsTrue(language.StartsWith("[Strings]\r\nCaves\r\nOther", StringComparison.Ordinal));
	}

	[TestMethod]
	public async Task Status_ReadsTheOpenBufferOrTheDiskThroughTheSnapshotSource()
	{
		var files = new Files();
		IEngineScriptIntegration integration = new ClassicScriptIntegration(s_workspace, files);

		Assert.AreEqual(new LevelScriptStatus(true, true), await integration.GetLevelStatusAsync("Caves", CancellationToken.None));
		Assert.AreEqual(new LevelScriptStatus(false, false), await integration.GetLevelStatusAsync("Temple", CancellationToken.None));

		// An unsaved buffer answers for itself: the source decides which text is current.
		files.Texts[ScriptPath] += "[Level]\r\nName= Temple\r\n";

		Assert.IsTrue((await integration.GetLevelStatusAsync("Temple", CancellationToken.None)).ScriptEntryDefined);
	}

	[TestMethod]
	public async Task Rename_ChangesTheNameOfTheLevelInTheScriptAndTheLanguageFile()
	{
		IEngineScriptIntegration integration = new ClassicScriptIntegration(s_workspace, new Files());

		WorkspaceEdit edit = await integration.RenameLevelAsync("Caves", "Dungeon", CancellationToken.None);

		StringAssert.Contains(ApplyTo(Script, edit, ScriptPath), "Name= Dungeon");
		StringAssert.Contains(ApplyTo(Language, edit, LanguagePath), "Dungeon");
		Assert.IsFalse(ApplyTo(Language, edit, LanguagePath).Contains("Caves\r\nOther", StringComparison.Ordinal));
	}

	[TestMethod]
	public async Task AFileTheEngineDoesNotHave_IsLeftOutOfTheEdit_InsteadOfFailingTheRequest()
	{
		var files = new Files();

		_ = files.Texts.Remove(LanguagePath);

		IEngineScriptIntegration integration = new ClassicScriptIntegration(s_workspace, files);

		WorkspaceEdit edit = await integration.RegisterLevelAsync(new LevelRegistration("Temple", "temple", 1, Horizon: false), CancellationToken.None);

		Assert.AreEqual(1, edit.DocumentEdits.Count);
		Assert.IsFalse((await integration.GetLevelStatusAsync("Caves", CancellationToken.None)).StringDefined);
	}

	[TestMethod]
	public async Task Trng_AddsAPluginEntryAndAnNgString_AndAnExistingPluginChangesNothing()
	{
		var integration = (ITrngScriptIntegration)new TrngScriptIntegration(s_workspace, new Files());

		WorkspaceEdit plugin = await integration.AddPluginEntryAsync("Sound", CancellationToken.None);

		StringAssert.Contains(ApplyTo(Script, plugin, ScriptPath), "Plugin= 1, Sound, IGNORE");
		Assert.IsFalse((await integration.AddPluginEntryAsync("Video", CancellationToken.None)).HasChanges, "A plugin that is listed already is not added twice.");

		const string withNg = Language + "[ExtraNG]\r\n0: First\r\n";
		var files = new Files(language: withNg);
		var ngIntegration = (ITrngScriptIntegration)new TrngScriptIntegration(s_workspace, files);

		WorkspaceEdit ng = await ngIntegration.AddNgStringAsync("Second", CancellationToken.None);

		StringAssert.Contains(ApplyTo(withNg, ng, LanguagePath), "1: Second");
	}

	[TestMethod]
	public void TheRegistry_CreatesTheTr4WithoutThePluginRequests_AndTrngWithThem()
	{
		var files = new Files();

		Assert.IsNotInstanceOfType(ScriptIntegrationRegistry.Create(ScriptIntegrationRegistry.Tr4, s_workspace, files), typeof(ITrngScriptIntegration));
		Assert.IsInstanceOfType(ScriptIntegrationRegistry.Create(ScriptIntegrationRegistry.Trng, s_workspace, files), typeof(ITrngScriptIntegration));
		Assert.IsNull(ScriptIntegrationRegistry.Create(new ScriptIntegrationId("nothing"), s_workspace, files));
	}
}
