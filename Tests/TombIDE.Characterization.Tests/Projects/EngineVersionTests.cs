using System.Diagnostics;
using System.IO.Compression;
using TombIDE.Characterization.Tests.Support;
using TombIDE.Fixtures;
using TombIDE.Shared.NewStructure;

namespace TombIDE.Characterization.Tests.Projects;

/// <summary>
/// Reading engine versions: the TRX version string rules (the <c>0.x</c> mapping of older releases), and the latest version that a project reads from the
/// executable inside the tracked preset archive. Research items 13 to 15 (plan step 0.4). The installed version of each engine is part of
/// <c>project-layout.json</c>, see <see cref="ProjectLayoutTests"/>.
/// </summary>
[TestClass]
public class EngineVersionTests
{
	private static readonly List<VersionCase> s_cases = ExpectedResults.Load<List<VersionCase>>("trx-version-parsing.json");

	public static IEnumerable<object[]> CaseIndexes
		=> s_cases.Select(static (_, index) => new object[] { index });

	[TestMethod]
	[DynamicData(nameof(CaseIndexes))]
	public void ATrxVersionStringIsParsedAsExpected(int index)
	{
		// Item 14.
		VersionCase versionCase = s_cases[index];

		if (versionCase.Error is not null)
		{
			Exception exception = ThrownBy(() => TRXVersionHelper.ParseTRXVersion(versionCase.Input, versionCase.LegacyPrefix));

			Assert.AreEqual(versionCase.Error, exception.GetType().Name, versionCase.Input);
			return;
		}

		Assert.AreEqual(versionCase.Expected, TRXVersionHelper.ParseTRXVersion(versionCase.Input, versionCase.LegacyPrefix).ToString(), versionCase.Input);
	}

	[TestMethod]
	public void AnInstalledVersionThatCannotBeReadIsZero()
	{
		// Every version reader falls back to 0.0, so a project with a broken executable still opens.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr1x);
		IGameProject project = LegacyProjects.Open(fixture);

		File.WriteAllText(fixture.Absolute("Engine/TRX.exe"), "not an executable");

		Assert.AreEqual(new Version(0, 0), project.GetCurrentEngineVersion());
	}

	[TestMethod]
	public void ATrngVersionHasItsSpacesAndCommasNormalised()
	{
		// Item 13: "1, 3, 0, 5" in the library becomes 1.3.0.5.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trng);

		Assert.AreEqual(new Version(1, 3, 0, 5), LegacyProjects.Open(fixture).GetCurrentEngineVersion());
	}

	[TestMethod]
	[DataRow(EngineIds.Trle)]
	[DataRow(EngineIds.Trng)]
	[DataRow(EngineIds.Tr2Main)]
	[DataRow(EngineIds.Tomb3)]
	public void AClassicProjectHasNoLatestVersion(string engineId)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);

		Assert.IsNull(LegacyProjects.Open(fixture).GetLatestEngineVersion());
	}

	[TestMethod]
	[DataRow(EngineIds.Ten, "TEN.zip", "TombEngine.exe")]
	[DataRow(EngineIds.Tr1x, "TR1.zip", "TRX.exe")]
	[DataRow(EngineIds.Tr2x, "TR2X.zip", "TRX.exe")]
	[DataRow(EngineIds.Tr3x, "TR3X.zip", "TRX.exe")]
	public void TheLatestVersionIsReadFromTheExecutableInTheTrackedPresetArchive(string engineId, string archiveName, string executableName)
	{
		// Item 15: this reads a real executable out of a tracked preset archive (TombIDE.Shared/TIDE/Templates/Presets).
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);
		string archivePath = Path.Combine(AppContext.BaseDirectory, "TIDE", "Templates", "Presets", archiveName);
		string extracted = workspace.PathOf("preset-" + executableName);

		using (ZipArchive archive = ZipFile.OpenRead(archivePath))
		{
			ZipArchiveEntry entry = archive.Entries.First(candidate => candidate.Name == executableName);

			entry.ExtractToFile(extracted);
		}

		FileVersionInfo info = FileVersionInfo.GetVersionInfo(extracted);
		string text = engineId == EngineIds.Ten ? info.FileVersion! : info.ProductVersion!.Replace("TRX ", string.Empty);

		Version? latest = LegacyProjects.Open(fixture).GetLatestEngineVersion();

		Assert.IsNotNull(latest);
		Assert.AreEqual(new Version(text), latest);
		Assert.IsTrue(latest > new Version(1, 0), "The archive holds a current release, not a placeholder.");
	}

	private static Exception ThrownBy(Action action)
	{
		try
		{
			action();
		}
		catch (Exception exception)
		{
			return exception;
		}

		throw new AssertFailedException("Nothing was thrown.");
	}
}
