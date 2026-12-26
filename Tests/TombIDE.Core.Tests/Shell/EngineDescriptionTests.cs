using System.Text.Json;
using TombIDE.Core.Engines;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The texts of the engine selection view: each engine shows the credit and the warnings of the engine help window of the old IDE.
/// </summary>
[TestClass]
public class EngineDescriptionTests
{
	private static readonly (string Engine, string Credit, string[] Notes)[] s_expected =
	[
		(EngineIds.Ten, "by: The Tomb Engine Team", ["changes to the scripting API may occur"]),
		(EngineIds.Trle, "by: Core Design", ["has never received any updates", "may not function correctly on modern systems"]),
		(EngineIds.Trng, "by: Paolone", ["Windows Defender", "false positive", "dgVoodoo"]),
		(EngineIds.Trngce, "by: the TRNG community", ["does not ship with TombIDE", "Install from File"]),
		(EngineIds.Tr1x, "by: Lost Artefacts Team", []),
		(EngineIds.Tr2x, "by: Lost Artefacts Team", []),
		(EngineIds.Tr3x, "by: Lost Artefacts Team", [])
	];

	private static string GetAbout(string engineId)
	{
		string file = Path.Combine(EchoLocalizer.LanguageFolder(), "EN", "TombIDE.json");
		using JsonDocument document = JsonDocument.Parse(File.ReadAllText(file));
		JsonElement engine = document.RootElement.GetProperty("Shell").GetProperty("NewProject").GetProperty("Engines").GetProperty(engineId);

		return engine.GetProperty("About").GetString() ?? string.Empty;
	}

	[TestMethod]
	public void EveryEngineThatIsOfferedHasItsCreditLineAndItsWarnings()
	{
		foreach ((string engine, string credit, string[] notes) in s_expected)
		{
			string about = GetAbout(engine);

			StringAssert.Contains(about, credit, engine);

			foreach (string note in notes)
				StringAssert.Contains(about, note, engine);
		}
	}

	[TestMethod]
	public void NoEngineOfferedForNewProjectsIsMissingFromTheExpectedList()
	{
		string[] offered = [.. EngineCatalog.BuiltIn.Engines.Where(static engine => engine.OfferedForNewProjects).Select(static engine => engine.Id).Order()];

		CollectionAssert.AreEqual(offered, s_expected.Select(static entry => entry.Engine).Order().ToArray(), "A new engine needs its credit line in the list above and in the language file.");
	}

	[TestMethod]
	public void OnlyTheEnginesWithAWarningCarryOne()
	{
		foreach ((string engine, _, string[] notes) in s_expected)
		{
			bool hasNote = GetAbout(engine).Contains("**Note:**", StringComparison.Ordinal) || GetAbout(engine).Contains("**Warning:**", StringComparison.Ordinal);

			Assert.AreEqual(notes.Length > 0, hasNote, engine);
		}
	}
}
