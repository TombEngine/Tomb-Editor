using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using TombLib.Scripting.Engines.Integration;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Tests.Editing;

namespace TombLib.Scripting.Tests.Engines;

/// <summary>
/// A level in the scripts that TombIDE ships for the Tomb Engine, whose strings table has the names of items and of other things too: only the string of the level is read, renamed and removed.
/// </summary>
[TestClass]
public class TenPresetLevelTests
{
	private static readonly string s_folder = Path.Combine(Path.GetTempPath(), "Project");
	private static readonly string s_flow = Path.Combine(s_folder, "Gameflow.lua");
	private static readonly string s_strings = Path.Combine(s_folder, "Strings.lua");

	private readonly Dictionary<string, string> _texts = new(StringComparer.OrdinalIgnoreCase);

	[TestMethod]
	[DataRow("Old Mill")]
	[DataRow("Test Level")]
	[DataRow("Torch")]
	[DataRow("Passport")]
	[DataRow("HK")]
	public async Task ANewLevelIsComplete_AndOnlyItsOwnStringIsRenamedAndRemoved(string name)
	{
		IEngineScriptIntegration integration = CreateFromPreset();
		var original = new Dictionary<string, string>(_texts);

		await RegisterAsync(integration, name);

		var added = new Dictionary<string, string>(_texts);

		Assert.AreEqual(new LevelScriptStatus(true, true), await integration.GetLevelStatusAsync(name, CancellationToken.None));

		Apply(await integration.RenameLevelAsync(name, "New \"Mill\"", CancellationToken.None));
		Assert.AreEqual(added[s_strings].Replace($"my_level = {{ \"{name}\" }}", "my_level = { \"New \\\"Mill\\\"\" }", StringComparison.Ordinal), _texts[s_strings]);
		Assert.AreEqual(added[s_flow], _texts[s_flow]);
		Assert.AreEqual(new LevelScriptStatus(true, true), await integration.GetLevelStatusAsync("New \"Mill\"", CancellationToken.None));

		Apply(await integration.RenameLevelAsync("New \"Mill\"", name, CancellationToken.None));
		Assert.AreEqual(added[s_strings], _texts[s_strings]);

		Apply(await integration.RemoveLevelAsync(name, CancellationToken.None));
		Assert.AreEqual(original[s_strings].ReplaceLineEndings(), _texts[s_strings].ReplaceLineEndings());
		Assert.AreEqual(original[s_flow].ReplaceLineEndings().TrimEnd(), _texts[s_flow].ReplaceLineEndings().TrimEnd());
	}

	// The preset adds a level with the name already, so nothing tells which of the two is meant.
	[TestMethod]
	public async Task TwoLevelsWithOneNameAreThere_AndNeitherIsRenamedOrRemoved()
	{
		IEngineScriptIntegration integration = CreateFromPreset();

		await RegisterAsync(integration, "Title");

		Assert.AreEqual(new LevelScriptStatus(true, true), await integration.GetLevelStatusAsync("Title", CancellationToken.None));
		Assert.IsFalse((await integration.RenameLevelAsync("Title", "Mill", CancellationToken.None)).HasChanges);
		Assert.IsFalse((await integration.RemoveLevelAsync("Title", CancellationToken.None)).HasChanges);
	}

	[TestMethod]
	public async Task AStringThatNoLevelHas_IsNotRenamed()
	{
		IEngineScriptIntegration integration = CreateFromPreset();

		Assert.AreEqual(new LevelScriptStatus(false, true), await integration.GetLevelStatusAsync("Torch", CancellationToken.None));
		Assert.IsFalse((await integration.RenameLevelAsync("Torch", "Mill", CancellationToken.None)).HasChanges);
	}

	// The key of a string is what nameKey says, and the variable of the level only without it.
	[TestMethod]
	[DataRow("{ \"Caves\", \"Jaskinie\" }")]
	[DataRow("{\n\t\t-- English\n\t\t\"Caves\",\n\t\t\"Caves\"\n\t}")]
	public async Task ALevelWhoseVariableHasAnotherName_IsFoundByItsNameKey(string entry)
	{
		const string Flow = "local Flow = TEN.Flow\nlevel1 = Flow.Level()\nlevel1.nameKey = \"cave\"\nFlow.AddLevel(level1)\nFlow.EnableFlyCheat(true)\n";
		string strings = "local strings =\n{\n\tlevel1 = { \"Caves\" },\n\tcave = " + entry + ",\n}\n";

		_texts[s_flow] = Flow;
		_texts[s_strings] = strings;

		IEngineScriptIntegration integration = Create();

		Assert.IsTrue((await integration.GetLevelStatusAsync("Caves", CancellationToken.None)).ScriptEntryDefined);
		Apply(await integration.RenameLevelAsync("Caves", "Mill", CancellationToken.None));
		Assert.AreEqual(strings.Replace(entry, new Regex("Caves").Replace(entry, "Mill", 1), StringComparison.Ordinal), _texts[s_strings]);

		Apply(await integration.RemoveLevelAsync("Mill", CancellationToken.None));
		Assert.AreEqual("local Flow = TEN.Flow\nFlow.EnableFlyCheat(true)\n", _texts[s_flow]);
		Assert.AreEqual("local strings =\n{\n\tlevel1 = { \"Caves\" },\n}\n", _texts[s_strings]);
	}

	private async Task RegisterAsync(IEngineScriptIntegration integration, string name)
		=> Apply(await integration.RegisterLevelAsync(new LevelRegistration(name, "my_level", 5, false), CancellationToken.None));

	private IEngineScriptIntegration CreateFromPreset([CallerFilePath] string file = "")
	{
		using ZipArchive preset = ZipFile.OpenRead(Path.Combine(Path.GetDirectoryName(file)!, "..", "..", "..", "TombIDE", "TombIDE", "TIDE", "Templates", "Presets", "TEN.zip"));

		foreach (string path in new[] { s_flow, s_strings })
		{
			using var reader = new StreamReader(preset.GetEntry("Engine/Scripts/" + Path.GetFileName(path))!.Open());

			_texts[path] = reader.ReadToEnd();
		}

		return Create();
	}

	private IEngineScriptIntegration Create()
	{
		var workspace = new ScriptWorkspace(s_folder, s_folder, s_folder, new ScriptEngineProfile(new("ten"), [], [], [], [], null), new ScriptResourceLocator(AppContext.BaseDirectory))
		{
			MainScriptFile = s_flow,
			DefaultLanguageFile = s_strings
		};

		return ScriptIntegrationRegistry.Create(ScriptIntegrationRegistry.Ten, workspace, new Files(_texts)) ?? throw new InvalidOperationException("No Tomb Engine integration.");
	}

	private void Apply(WorkspaceEdit edit)
	{
		foreach (TextDocumentEdit change in edit.DocumentEdits)
			_texts[change.DocumentUri.LocalPath!] = WorkspaceEditText.Apply(_texts.GetValueOrDefault(change.DocumentUri.LocalPath!, string.Empty), new WorkspaceEdit([change]));
	}

	private sealed class Files(Dictionary<string, string> texts) : IDocumentSnapshotSource
	{
		public Task<ITextSnapshot?> GetSnapshotAsync(string filePath, CancellationToken cancellationToken = default)
			=> Task.FromResult<ITextSnapshot?>(texts.TryGetValue(filePath, out string? text) ? new StringTextSnapshot(text) : null);
	}
}
