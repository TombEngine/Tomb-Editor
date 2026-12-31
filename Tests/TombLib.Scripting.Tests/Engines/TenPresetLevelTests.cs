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
/// A level in the scripts that TombIDE ships for the Tomb Engine, whose strings table has the names of items and of other things too, and in scripts that are written by hand.
/// </summary>
[TestClass]
public class TenPresetLevelTests
{
	private static readonly string s_folder = Path.Combine(Path.GetTempPath(), "Project");
	private static readonly string s_flow = Path.Combine(s_folder, "Gameflow.lua");
	private static readonly string s_strings = Path.Combine(s_folder, "Strings.lua");

	private const string Flow = "caves = Level.new()\ncaves.nameKey = \"caves\"\nFlow.AddLevel(caves)\n";

	private readonly Dictionary<string, string> _texts = new(StringComparer.OrdinalIgnoreCase);

	[TestMethod]
	[DataRow("Old Mill", true)]
	[DataRow("Test Level", false)]
	[DataRow("Torch", false)]
	[DataRow("Passport", false)]
	[DataRow("HK", false)]
	[DataRow("Title", false)]
	public async Task ANewLevelIsComplete_AndOnlyItsOwnStringIsRenamed(string name, bool isOnlyString)
	{
		IEngineScriptIntegration integration = CreateFromPreset();
		var original = new Dictionary<string, string>(_texts);

		Apply(await integration.RegisterLevelAsync(new LevelRegistration(name, "my_level", 5, false), CancellationToken.None));

		var added = new Dictionary<string, string>(_texts);

		Assert.AreEqual(new LevelScriptStatus(true, true), await integration.GetLevelStatusAsync(name, CancellationToken.None));

		Apply(await integration.RenameLevelAsync(name, "New \"Mill\"", CancellationToken.None));
		Assert.AreEqual(added[s_strings].Replace($"my_level = {{ \"{name}\" }}", "my_level = { \"New \\\"Mill\\\"\" }", StringComparison.Ordinal), _texts[s_strings]);
		Assert.AreEqual(added[s_flow], _texts[s_flow]);
		Assert.AreEqual(new LevelScriptStatus(true, true), await integration.GetLevelStatusAsync("New \"Mill\"", CancellationToken.None));

		_texts[s_strings] = added[s_strings];

		// A removal is refused while several strings have the name.
		WorkspaceEdit removal = await integration.RemoveLevelAsync(name, CancellationToken.None);

		Assert.AreEqual(isOnlyString, removal.HasChanges);
		Apply(removal);

		if (isOnlyString)
		{
			Assert.AreEqual(original[s_strings].ReplaceLineEndings(), _texts[s_strings].ReplaceLineEndings());
			Assert.AreEqual(original[s_flow].ReplaceLineEndings().TrimEnd(), _texts[s_flow].ReplaceLineEndings().TrimEnd());
		}
	}

	[TestMethod]
	public async Task OfTwoLevelsWithOneName_TheFirstIsRenamed_AndNoneIsRemoved()
	{
		_texts[s_flow] = "TEN.Flow.AddLevel(b)\nTEN.Flow.AddLevel(a)\n";
		_texts[s_strings] = Table("\titem = { \"Caves\" },\n\ta = { \"Caves\" },\n\tb = { \"Caves\" },");

		IEngineScriptIntegration integration = Create();

		Assert.AreEqual(new LevelScriptStatus(true, true), await integration.GetLevelStatusAsync("Caves", CancellationToken.None));
		Assert.IsFalse((await integration.RemoveLevelAsync("Caves", CancellationToken.None)).HasChanges);
		Apply(await integration.RenameLevelAsync("Caves", "Mill", CancellationToken.None));
		Assert.AreEqual(Table("\titem = { \"Caves\" },\n\ta = { \"Mill\" },\n\tb = { \"Caves\" },"), _texts[s_strings]);
	}

	// The scripts are written by hand too, so the string of a level is renamed in whatever way the level is defined and the table is laid out.
	[TestMethod]
	[DataRow(Flow, "\tcaves = { --[[ English ]] \"Caves\", --[[ Polish ]] \"Jaskinie\" },")]
	[DataRow(Flow, "\t--[[ 1 ]] caves = { \"Caves\" },")]
	[DataRow(Flow, "\tcaves =\n\t{\n\t\t--[[ English ]] \"Caves\",\n\t\t--[[ Polish ]] \"Jaskinie\"\n\t},")]
	[DataRow(Flow, "\t[\"caves\"] = { \"Caves\" },")]
	[DataRow("-- Flow.AddLevel(caves)\n", "\tcaves = { \"Caves\" },")]
	[DataRow("caves = Level.new(); caves.nameKey = \"caves\"; Flow.AddLevel(caves)\n", "\tcaves = { \"Caves\" },")]
	[DataRow("levels.caves = Level.new()\nlevels.caves.nameKey = \"caves\"\nFlow.AddLevel(levels.caves)\n", "\tcaves = { \"Caves\" },")]
	[DataRow("level = Level.new()\nlevel.nameKey = \"caves\"\nFlow.AddLevel(level)\nlevel = Level.new()\nlevel.nameKey = \"other\"\nFlow.AddLevel(level)\n", "\tcaves = { \"Caves\" },")]
	public async Task OnlyTheNameChanges_InEveryFormOfTheScripts(string flow, string entry)
	{
		foreach (string start in new[] { "local strings =\n{\n", "strings =\n{\n", "strings = {\n" })
		foreach (string newLine in new[] { "\n", "\r\n" })
		{
			string strings = (start + entry + "\n\tlast = { \"Last\" }\n}\nTEN.Flow.SetStrings(strings)\n").ReplaceLineEndings(newLine);

			_texts[s_flow] = flow.ReplaceLineEndings(newLine);
			_texts[s_strings] = strings;

			Apply(await Create().RenameLevelAsync("Caves", "Mill", CancellationToken.None));
			Assert.AreEqual(strings.Replace("\"Caves\"", "\"Mill\"", StringComparison.Ordinal), _texts[s_strings]);
		}
	}

	[TestMethod]
	public async Task ALevelWhoseVariableOthersUseToo_IsNotRemoved()
	{
		string flow = string.Concat(new[] { "alpha", "beta", "gamma" }.Select(static key => $"level = Level.new()\nlevel.nameKey = \"{key}\"\nFlow.AddLevel(level)\n\n"));

		_texts[s_flow] = flow;
		_texts[s_strings] = Table("\talpha = { \"Alpha\" },\n\tbeta = { \"Beta\" },\n\tgamma = { \"Gamma\" },");

		Assert.IsFalse((await Create().RemoveLevelAsync("Gamma", CancellationToken.None)).HasChanges);
	}

	private static string Table(string entries)
		=> "local strings =\n{\n" + entries + "\n}\nTEN.Flow.SetStrings(strings)\n";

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
