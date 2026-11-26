using TombIDE.Characterization.Tests.Support;
using TombIDE.Fixtures;
using TombIDE.ProjectMaster.Services.EngineUpdate;
using TombIDE.ProjectMaster.Services.EngineVersion;
using TombIDE.ProjectMaster.Services.FileExtraction;
using TombIDE.Shared.NewStructure;
using TombLib.LevelData;

namespace TombIDE.Characterization.Tests.EngineUpdate;

/// <summary>
/// The engine update of the legacy code: which engines have an update service, the oldest version that may be updated, and the file rules of the update
/// itself (<c>ApplyUpdate</c>, the part of <c>UpdateEngine</c> that has no dialog). Research items 56 to 59 (plan step 0.4).
/// The confirmation texts and the TEN API step of <c>UpdateEngine</c> need a message box and are not covered.
/// </summary>
[TestClass]
public class EngineUpdateTests
{
	private static readonly Dictionary<string, UpdateExpectation> s_expected = ExpectedResults.Load<Dictionary<string, UpdateExpectation>>("engine-update.json");
	private static readonly Dictionary<string, UpdateGate?> s_gates = ExpectedResults.Load<Dictionary<string, UpdateGate?>>("engine-update-gates.json");

	public static IEnumerable<object[]> ScenarioKeys
		=> s_expected.Keys.Select(static key => new object[] { key });

	public static IEnumerable<object[]> EngineKeys
		=> s_gates.Keys.Select(static key => new object[] { key });

	[TestMethod]
	[DynamicData(nameof(ScenarioKeys))]
	public void TheUpdateReplacesDeletesAndKeepsTheExpectedFiles(string key)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(Scenarios.EngineOf(key));
		IGameProject project = LegacyProjects.Open(fixture);
		string presets = workspace.PathOf("Presets");
		string shared = workspace.PathOf("Shared");

		FixtureContent.SeedForUpdate(fixture);
		FixtureContent.CreateUpdatePackages(presets, shared);

		if (fixture.EngineId == EngineIds.Ten)
			new TombEngineUpdateService(new FileExtractionService()).ApplyUpdate(project, key.EndsWith("crossing-1.6", StringComparison.Ordinal), presets, shared);
		else
			new TRXUpdateService(new FileExtractionService(), project.GameVersion).ApplyUpdate(project, presets);

		foreach ((string file, string? expectedText) in s_expected[key].Files)
		{
			string path = fixture.Absolute(file);

			if (expectedText is null)
				Assert.IsFalse(File.Exists(path), file + " should be deleted");
			else
				Assert.AreEqual(expectedText, File.ReadAllText(path), file);
		}
	}

	[TestMethod]
	[DynamicData(nameof(EngineKeys))]
	public void OnlyTenAndTheTrxEnginesHaveAnUpdateService(string engineId)
	{
		// Item 56.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);
		IGameProject project = LegacyProjects.Open(fixture);

		IEngineUpdateService? service = new EngineUpdateServiceFactory(new FileExtractionService()).GetUpdateService(project.GameVersion);

		Assert.AreEqual(s_gates[engineId] is not null, service is not null);
	}

	[TestMethod]
	public void TheOriginalTr1AndTheTr1xValueBothGetTheTrxUpdateService()
	{
		var factory = new EngineUpdateServiceFactory(new FileExtractionService());

		Assert.IsInstanceOfType(factory.GetUpdateService(TRVersion.Game.TR1), typeof(TRXUpdateService));
		Assert.IsInstanceOfType(factory.GetUpdateService(TRVersion.Game.TR1X), typeof(TRXUpdateService));
		Assert.IsInstanceOfType(factory.GetUpdateService(TRVersion.Game.TombEngine), typeof(TombEngineUpdateService));
	}

	[TestMethod]
	[DynamicData(nameof(EngineKeys))]
	public void TheOldestVersionThatMayBeUpdatedIsFixedPerEngine(string engineId)
	{
		// Item 57.
		UpdateGate? gate = s_gates[engineId];

		if (gate is null)
			return;

		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);
		IEngineUpdateService service = new EngineUpdateServiceFactory(new FileExtractionService()).GetUpdateService(LegacyProjects.Open(fixture).GameVersion)!;

		Assert.IsTrue(service.CanAutoUpdate(new Version(gate.Minimum), out string? reason), "minimum");
		Assert.IsNull(reason);

		Assert.IsFalse(service.CanAutoUpdate(new Version(gate.BelowMinimum), out reason), "below the minimum");
		Assert.AreEqual(gate.BlockReason, reason);

		Assert.IsFalse(service.CanAutoUpdate(new Version(0, 0), out _), "unreadable installed version");
	}

	[TestMethod]
	public void TheVersionInfoCombinesTheInstalledVersionTheLatestVersionAndTheUpdateGate()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject tr1x = workspace.CreateProject(EngineIds.Tr1x, name: "Trx Project");
		FixtureProject trle = workspace.CreateProject(EngineIds.Trle, name: "Classic Project");
		var service = new EngineVersionService(new EngineUpdateServiceFactory(new FileExtractionService()));

		EngineVersionInfo trxInfo = service.GetVersionInfo(LegacyProjects.Open(tr1x));
		EngineVersionInfo classicInfo = service.GetVersionInfo(LegacyProjects.Open(trle));

		Assert.AreEqual(new Version(1, 12, 3), trxInfo.CurrentVersion);
		Assert.IsNotNull(trxInfo.LatestVersion);
		Assert.IsTrue(trxInfo.SupportsAutoUpdate);

		Assert.AreEqual(new Version(1, 0), classicInfo.CurrentVersion);
		Assert.IsNull(classicInfo.LatestVersion);
		Assert.IsFalse(classicInfo.SupportsAutoUpdate);
		Assert.IsNull(classicInfo.AutoUpdateBlockReason);
	}
}
