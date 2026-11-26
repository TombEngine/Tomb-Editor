using System.Diagnostics;
using System.IO.Compression;
using TombIDE.Core.Engines;
using TombIDE.Core.Tests.Architecture;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Engines;

/// <summary>
/// Reading the installed version of an engine (plan step 1.2): the TRX version mapping and the version sources. The cases are the phase 0 fixtures that the legacy
/// code produced (<c>trx-version-parsing.json</c> and the installed version of <c>project-layout.json</c>); the result through Core is the same.
/// </summary>
[TestClass]
public class TrxVersionTests
{
	private static readonly List<VersionCase> s_cases = ExpectedResults.Load<List<VersionCase>>("trx-version-parsing.json");
	private static readonly Dictionary<string, ProjectLayout> s_layouts = ExpectedResults.Load<Dictionary<string, ProjectLayout>>("project-layout.json");

	public static IEnumerable<object[]> CaseIndexes
		=> s_cases.Select(static (_, index) => new object[] { index });

	public static IEnumerable<object[]> LayoutKeys
		=> s_layouts.Keys.Select(static key => new object[] { key });

	[TestMethod]
	[DynamicData(nameof(CaseIndexes))]
	public void ATrxVersionTextIsParsedAsInTheLegacyCode(int index)
	{
		VersionCase versionCase = s_cases[index];

		if (versionCase.Error is not null)
		{
			Exception exception = Assert.ThrowsException<FormatException>(() => TrxVersionParser.Parse(versionCase.Input, versionCase.LegacyPrefix), versionCase.Input);

			Assert.AreEqual(versionCase.Error, exception.GetType().Name);
			return;
		}

		Assert.AreEqual(versionCase.Expected, TrxVersionParser.Parse(versionCase.Input, versionCase.LegacyPrefix).ToString(), versionCase.Input);
	}

	[TestMethod]
	[DynamicData(nameof(LayoutKeys))]
	public void TheInstalledVersionOfAFixtureProjectIsTheOneThatTheLegacyCodeReads(string key)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = Support.Scenarios.Create(workspace, key);
		EngineDefinition engine = EngineCatalog.BuiltIn.Get(Support.Scenarios.EngineOf(key));
		string engineRoot = fixture.Options.LegacyStructure ? fixture.Root : fixture.Absolute("Engine");

		Assert.AreEqual(s_layouts[key].InstalledVersion, InstalledVersionReader.Read(engine, engineRoot).ToString());
	}

	[TestMethod]
	public void AnInstalledVersionThatCannotBeReadIsZero()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr1x);
		EngineDefinition engine = EngineCatalog.BuiltIn.Get(EngineIds.Tr1x);

		File.WriteAllText(fixture.Absolute("Engine/TRX.exe"), "not an executable");

		Assert.AreEqual(InstalledVersionReader.Unknown, InstalledVersionReader.Read(engine, fixture.Absolute("Engine")));
		Assert.AreEqual(new Version(0, 0), InstalledVersionReader.Unknown);

		File.Delete(fixture.Absolute("Engine/TRX.exe"));

		Assert.AreEqual(InstalledVersionReader.Unknown, InstalledVersionReader.Read(engine, fixture.Absolute("Engine")), "No executable");
	}

	[TestMethod]
	public void ATrngVersionHasItsSpacesAndCommasNormalised()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trng);

		Assert.AreEqual(new Version(1, 3, 0, 5), InstalledVersionReader.Read(EngineCatalog.BuiltIn.Get(EngineIds.Trng), fixture.Absolute("Engine")));
	}

	[TestMethod]
	public void TheTrleHasAConstantVersionAndNeedsNoFile()
	{
		Assert.AreEqual(new Version(1, 0), InstalledVersionReader.Read(EngineCatalog.BuiltIn.Get(EngineIds.Trle), Path.Combine(Path.GetTempPath(), "does-not-exist")));
	}

	[TestMethod]
	[DataRow(EngineIds.Tr1x)]
	[DataRow(EngineIds.Tr2x)]
	[DataRow(EngineIds.Tr3x)]
	public void ARealTrxExecutableOfAPresetArchiveHasAVersionThatIsRead(string engineId)
	{
		// The tracked preset archives hold the real executable of the TRX engine; its version text is "TRX 1.12", with no game in it.
		string archive = Path.Combine(NewProjects.RepositoryRoot, "TombIDE", "TombIDE.Shared", "TIDE", "Templates", "Presets", "TR2X.zip");

		using var workspace = new FixtureWorkspace();
		string engineRoot = workspace.PathOf("Engine");

		Directory.CreateDirectory(engineRoot);

		using (ZipArchive zip = ZipFile.OpenRead(archive))
		{
			zip.Entries.First(static entry => entry.Name == "TRX.exe").ExtractToFile(Path.Combine(engineRoot, "TRX.exe"));
		}

		string text = FileVersionInfo.GetVersionInfo(Path.Combine(engineRoot, "TRX.exe")).ProductVersion!;
		Version read = InstalledVersionReader.Read(EngineCatalog.BuiltIn.Get(engineId), engineRoot);

		StringAssert.StartsWith(text, TrxVersionParser.ModernPrefix);
		Assert.AreEqual(new Version(text[TrxVersionParser.ModernPrefix.Length..]), read);
		Assert.IsTrue(read > new Version(1, 0), "The archive holds a current release, not a placeholder.");
	}

	[TestMethod]
	public void ReadingTheVersionOfAnEngineWithPlatformFoldersFollowsTheSameRuleAsTheExecutableSearch()
	{
		// Item 5: the executable of the Tomb Engine is in the platform folder of the operating system.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Ten);
		EngineDefinition engine = EngineCatalog.BuiltIn.Get(EngineIds.Ten);

		Assert.AreEqual(fixture.Absolute("Engine/Bin/x64/TombEngine.exe"), EngineExecutables.Find(engine, fixture.Absolute("Engine")));

		Directory.Delete(fixture.Absolute("Engine/Bin"), recursive: true);
		FixtureProjects.WriteText(fixture.Root, "Engine/TombEngine.exe");

		Assert.AreEqual(fixture.Absolute("Engine/TombEngine.exe"), EngineExecutables.Find(engine, fixture.Absolute("Engine")));

		File.Delete(fixture.Absolute("Engine/TombEngine.exe"));

		Assert.IsNull(EngineExecutables.Find(engine, fixture.Absolute("Engine")));
	}

	[TestMethod]
	public void TheTrxExecutableNameFollowsAPriorityOrder()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr1x);
		EngineDefinition engine = EngineCatalog.BuiltIn.Get(EngineIds.Tr1x);
		string[] namesInPriorityOrder = ["TRX.exe", "TR1X.exe", "Tomb1Main.exe"];

		foreach (string name in namesInPriorityOrder)
			FixtureProjects.WriteText(fixture.Root, "Engine/" + name);

		foreach (string name in namesInPriorityOrder)
		{
			Assert.AreEqual(fixture.Absolute("Engine/" + name), EngineExecutables.Find(engine, fixture.Absolute("Engine")));

			File.Delete(fixture.Absolute("Engine/" + name));
		}

		Assert.IsNull(EngineExecutables.Find(engine, fixture.Absolute("Engine")));
	}
}
