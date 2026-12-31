using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using TombLib.Scripting.Engines.Integration;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Tests.Editing;

namespace TombLib.Scripting.Tests.Engines;

/// <summary>
/// A level in the game flow files that TombIDE ships: what a registration writes is read again, so the level can be renamed and removed, whatever the line ends of the files are.
/// </summary>
[TestClass]
public class TrxPresetLevelTests
{
	private static readonly string s_projectFolder = Path.Combine(Path.GetTempPath(), "Project");
	private static readonly string s_scriptPath = Path.Combine(s_projectFolder, "gameflow.json5");
	private static readonly string s_stringsPath = Path.Combine(s_projectFolder, "strings.json5");

	private readonly Dictionary<string, string> _texts = new(StringComparer.OrdinalIgnoreCase);

	[TestMethod]
	[DataRow("TR1.zip", "tr1", "\n")]
	[DataRow("TR1.zip", "tr1", "\r\n")]
	[DataRow("TR2X.zip", "tr2", "\n")]
	[DataRow("TR2X.zip", "tr2", "\r\n")]
	[DataRow("TR3X.zip", "tr3", "\n")]
	[DataRow("TR3X.zip", "tr3", "\r\n")]
	public async Task ALevelThatWasAddedToAPreset_CanBeRenamedAndRemoved_AndNothingElseChanges(string preset, string engine, string newLine)
	{
		using (ZipArchive archive = ZipFile.OpenRead(FindPreset(preset)))
		{
			_texts[s_scriptPath] = Read(archive, $"Engine/cfg/{engine}/gameflow.json5").ReplaceLineEndings(newLine);
			_texts[s_stringsPath] = Read(archive, $"Engine/cfg/{engine}/strings.json5").ReplaceLineEndings(newLine);
		}

		IEngineScriptIntegration integration = Create();
		var original = new Dictionary<string, string>(_texts);

		Apply(await integration.RegisterLevelAsync(new LevelRegistration("The \"Old\" Mill", "mill", 5, false), CancellationToken.None));

		Assert.IsTrue(_texts[s_scriptPath].Contains(newLine + "        // Level 2: The \"Old\" Mill" + newLine, StringComparison.Ordinal), "The new level is named as the one above it.");

		var added = new Dictionary<string, string>(_texts);

		foreach (string text in added.Values)
			Assert.AreEqual(text, text.ReplaceLineEndings(newLine));

		// The name in the comment alone does for a file without titles.
		_ = _texts.Remove(s_stringsPath);
		Assert.IsTrue((await integration.GetLevelStatusAsync("The \"Old\" Mill", CancellationToken.None)).ScriptEntryDefined);
		Assert.IsTrue((await integration.RemoveLevelAsync("The \"Old\" Mill", CancellationToken.None)).HasChanges);
		_texts[s_stringsPath] = added[s_stringsPath];

		Apply(await integration.RenameLevelAsync("The \"Old\" Mill", "New \\ \"Mill\"", CancellationToken.None));
		Assert.AreEqual(added[s_stringsPath].Replace("The \\\"Old\\\" Mill", "New \\\\ \\\"Mill\\\"", StringComparison.Ordinal), _texts[s_stringsPath]);
		Assert.AreNotEqual(added[s_stringsPath], _texts[s_stringsPath]);
		Assert.IsTrue((await integration.GetLevelStatusAsync("New \\ \"Mill\"", CancellationToken.None)).ScriptEntryDefined);

		Apply(await integration.RemoveLevelAsync("New \\ \"Mill\"", CancellationToken.None));
		Assert.AreEqual(original[s_scriptPath], _texts[s_scriptPath]);
		Assert.AreEqual(original[s_stringsPath], _texts[s_stringsPath]);
	}

	[TestMethod]
	[DataRow("{\"title\": \"Caves\"},", "{\"title\": \"Dungeon\"},")]
	[DataRow("{\"path\": \"Caves.phd\", \"title\": \"Caves\"}", "{\"path\": \"Caves.phd\", \"title\": \"Dungeon\"}")]
	[DataRow("{\"title\": \"Caves\", \"path\": \"Caves.phd\",}, // Caves", "{\"title\": \"Dungeon\", \"path\": \"Caves.phd\",}, // Caves")]
	[DataRow("{\"title\": \"A\"}, {\"title\": \"Caves\"}, {\"title\": \"Caves\"}", "{\"title\": \"A\"}, {\"title\": \"Dungeon\"}, {\"title\": \"Caves\"}")]
	[DataRow("{\r\n\t\"title\" :\r\n\t\t\"Caves\" /* Caves */,\r\n},", "{\r\n\t\"title\" :\r\n\t\t\"Dungeon\" /* Caves */,\r\n},")]
	[DataRow("// {\"title\": \"Caves\"},\n{title: 'Caves',},", "// {\"title\": \"Caves\"},\n{title: 'Dungeon',},")]
	[DataRow("/*\n{\"title\": \"Caves\"},\n*/ {\"title\": \"Caves\"}", "/*\n{\"title\": \"Caves\"},\n*/ {\"title\": \"Dungeon\"}")]
	public async Task ATitleIsFoundHoweverItIsWritten_AndOnlyItChanges(string entry, string renamed)
	{
		const string Start = "{\n\"levels\": [\n";
		const string End = "\n],\n}\n";

		_texts[s_scriptPath] = "{ \"engine\": 1, \"levels\": [] }";
		_texts[s_stringsPath] = Start + entry + End;

		IEngineScriptIntegration integration = Create();

		Assert.IsTrue((await integration.GetLevelStatusAsync("Caves", CancellationToken.None)).ScriptEntryDefined);
		Apply(await integration.RenameLevelAsync("Caves", "Dungeon", CancellationToken.None));
		Assert.AreEqual(Start + renamed + End, _texts[s_stringsPath]);
	}

	// A rename leaves the comment above the entry, which then has the old name.
	[TestMethod]
	[DataRow(true)]
	[DataRow(false)]
	public async Task TheOldNameOfARenamedLevelIsNobodysName(bool hasStrings)
	{
		_texts[s_scriptPath] = "{\n\"levels\": [\n// Level 1: Caves\n{\"path\": \"a.phd\"" + (hasStrings ? "" : ", \"title\": \"Caves\"") + "},\n// Level 2: Venice\n{\"path\": \"b.phd\"},\n]\n}\n";

		if (hasStrings)
			_texts[s_stringsPath] = "{\n\"levels\": [\n{\"title\": \"Caves\"},\n{},\n]\n}\n";

		IEngineScriptIntegration integration = Create();

		Apply(await integration.RenameLevelAsync("Caves", "Dungeon", CancellationToken.None));

		Assert.AreEqual(new LevelScriptStatus(false, false), await integration.GetLevelStatusAsync("Caves", CancellationToken.None));
		Assert.IsFalse((await integration.RemoveLevelAsync("Caves", CancellationToken.None)).HasChanges);
		Assert.IsTrue((await integration.GetLevelStatusAsync("Dungeon", CancellationToken.None)).ScriptEntryDefined);

		// The entry without a title in either file still has the name of its comment.
		Assert.IsTrue((await integration.GetLevelStatusAsync("Venice", CancellationToken.None)).ScriptEntryDefined);
		Assert.IsTrue((await integration.RemoveLevelAsync("Venice", CancellationToken.None)).HasChanges);
	}

	private static string FindPreset(string name, [CallerFilePath] string file = "")
		=> Path.Combine(Path.GetDirectoryName(file)!, "..", "..", "..", "TombIDE", "TombIDE", "TIDE", "Templates", "Presets", name);

	private static string Read(ZipArchive archive, string name)
	{
		using var reader = new StreamReader(archive.GetEntry(name)!.Open());

		return reader.ReadToEnd();
	}

	private IEngineScriptIntegration Create()
	{
		var workspace = new ScriptWorkspace(s_projectFolder, s_projectFolder, s_projectFolder, new ScriptEngineProfile(new("trx"), [], [], [], [], null), new ScriptResourceLocator(AppContext.BaseDirectory))
		{
			MainScriptFile = s_scriptPath
		};

		return ScriptIntegrationRegistry.Create(ScriptIntegrationRegistry.Trx, workspace, new Files(_texts)) ?? throw new InvalidOperationException("No TRX integration.");
	}

	private void Apply(WorkspaceEdit edit)
	{
		foreach (TextDocumentEdit change in edit.DocumentEdits)
			_texts[change.DocumentUri.LocalPath!] = WorkspaceEditText.Apply(_texts[change.DocumentUri.LocalPath!], new WorkspaceEdit([change]));
	}

	private sealed class Files(Dictionary<string, string> texts) : IDocumentSnapshotSource
	{
		public Task<ITextSnapshot?> GetSnapshotAsync(string filePath, CancellationToken cancellationToken = default)
			=> Task.FromResult<ITextSnapshot?>(texts.TryGetValue(filePath, out string? text) ? new StringTextSnapshot(text) : null);
	}
}
