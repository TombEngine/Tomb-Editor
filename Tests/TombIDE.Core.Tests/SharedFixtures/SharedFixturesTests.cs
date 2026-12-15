using System.Text.Json;
using TombIDE.Fixtures;

namespace TombIDE.Core.Tests.SharedFixtures;

/// <summary>
/// The fixtures of these tests, which the characterization tests of the removed WinForms TombIDE shared (plan step 0.3): they must generate and load here exactly as they do there, so that
/// the expected results can be compared through Core in phase 1.
/// </summary>
[TestClass]
public class SharedFixturesTests
{
	private static string ExpectedFolder
		=> Path.Combine(AppContext.BaseDirectory, "Fixtures", "Expected");

	[TestMethod]
	public void EveryExpectedResultsFileIsValidJson()
	{
		string[] files = Directory.GetFiles(ExpectedFolder, "*.json");

		Assert.IsTrue(files.Length > 0, "No expected-results files were copied next to the test assembly.");

		foreach (string file in files)
		{
			using JsonDocument document = JsonDocument.Parse(File.ReadAllText(file));

			Assert.IsTrue(document.RootElement.ValueKind is JsonValueKind.Object or JsonValueKind.Array, file);
		}
	}

	[TestMethod]
	public void TheExpectedResultsOfAnEngineAreKeyedByAnEngineIdAndAnOptionalVariant()
	{
		foreach (string file in Directory.GetFiles(ExpectedFolder, "*.json"))
		{
			using JsonDocument document = JsonDocument.Parse(File.ReadAllText(file));

			if (document.RootElement.ValueKind != JsonValueKind.Object)
				continue;

			foreach (JsonProperty property in document.RootElement.EnumerateObject())
				CollectionAssert.Contains(EngineIds.All.ToList(), property.Name.Split(':')[0], Path.GetFileName(file) + ": " + property.Name);
		}
	}

	[TestMethod]
	public void EveryEngineHasAFixtureProjectThatIsGeneratedHere()
	{
		foreach (string engineId in EngineIds.All)
		{
			using var workspace = new FixtureWorkspace();

			FixtureProject project = workspace.CreateProject(engineId);

			Assert.IsTrue(File.Exists(project.Absolute(project.ExecutablePath)), engineId);
			Assert.IsTrue(File.Exists(project.TrprojPath), engineId);
		}
	}

	[TestMethod]
	public void TheV1ProjectModelOfEveryEngineIsAvailable()
	{
		Dictionary<string, ProjectSummary> expected = ExpectedResults.Load<Dictionary<string, ProjectSummary>>("trproj-v1.json");

		foreach (string engineId in EngineIds.All)
			Assert.AreEqual(engineId, expected[engineId].Engine);
	}
}
