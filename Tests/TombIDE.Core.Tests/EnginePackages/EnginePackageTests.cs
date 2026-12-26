using System.Text.Json;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.Engines;
using TombIDE.Core.Extraction;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.EnginePackages;

/// <summary>
/// The package sources, the index with its SHA-256 hashes and the reading of the version of the engine in a package.
/// </summary>
[TestClass]
public class EnginePackageTests
{
	private static readonly IEngineCatalog s_catalog = EngineCatalog.BuiltIn;

	private FixtureWorkspace _workspace = null!;

	private string Root => _workspace.Root;

	public static IEnumerable<object[]> EngineIdRows
		=> EngineIds.All.Select(static id => new object[] { id });

	[TestInitialize]
	public void CreateWorkspace()
		=> _workspace = new FixtureWorkspace();

	[TestCleanup]
	public void DeleteWorkspace()
		=> _workspace.Dispose();

	[TestMethod]
	public async Task TheBundledSourceOffersTheFileThatEachEngineNamesAndNothingElse()
	{
		string presets = Path.Combine(Root, "Presets");

		_ = Zips.Write(Path.Combine(presets, "TEN.zip"), "x", "Engine/");
		_ = Zips.Write(Path.Combine(presets, "TR1.zip"), "x", "Engine/");
		_ = Zips.Write(Path.Combine(presets, "Unrelated.zip"), "x", "Engine/");

		IReadOnlyList<EnginePackage> packages = await new BundledPackageSource(s_catalog, presets).ListAsync();

		CollectionAssert.AreEquivalent(new[] { EngineIds.Ten, EngineIds.Tr1x }, packages.Select(static package => package.Engine).ToArray());
		Assert.IsTrue(packages.All(static package => package.Version is null && package.Sha256 is null), "Without an index the source knows no version and no hash");
		Assert.AreEqual(Path.Combine(presets, "TR1.zip"), packages.Single(static package => package.Engine == EngineIds.Tr1x).FilePath);
	}

	[TestMethod]
	public async Task WithoutARemoteSource_AnEngineWhosePackageIsMissingIsNotAvailable_NotOffline()
	{
		string presets = Path.Combine(Root, "Presets");

		_ = Zips.Write(Path.Combine(presets, "TEN.zip"), "x", "Engine/");

		var catalog = new EnginePackageCatalog(s_catalog, new BundledPackageSource(s_catalog, presets), new InstalledPackageSource(s_catalog, Path.Combine(Root, "Installed")), new DeferredRemotePackageSource());
		EngineOffers offers = await catalog.GetOffersAsync();

		Assert.IsTrue(offers.IsRemoteReachable, "There is no remote source to be offline from, so the page shows no Retry.");
		Assert.AreEqual(EngineAvailability.Bundled, offers.Offers.Single(static offer => offer.Engine.Id == EngineIds.Ten).Availability);
		Assert.IsTrue(offers.Offers.Where(static offer => offer.Engine.Id is not (EngineIds.Ten or EngineIds.Trngce)).All(static offer => offer.Availability == EngineAvailability.NotAvailable),
			string.Join(", ", offers.Offers.Select(static offer => offer.Engine.Id + "=" + offer.Availability)));
	}

	[TestMethod]
	public async Task AnEngineThatIsDownloadedSeparatelyIsOfferedAsSuch_UntilItsPackageIsInstalledFromAFile()
	{
		string presets = Path.Combine(Root, "Presets");
		var remote = new CountingRemoteSource();

		// Every other engine has its bundled package, so only the community edition is without one; it is not looked up at the remote source.
		foreach (EngineDefinition engine in s_catalog.Engines.Where(static engine => !engine.Install.DownloadedSeparately))
			_ = Zips.Write(Path.Combine(presets, engine.Install.PresetArchive), "x", "Engine/");

		var catalog = new EnginePackageCatalog(s_catalog, new BundledPackageSource(s_catalog, presets), new InstalledPackageSource(s_catalog, Path.Combine(Root, "Installed")), remote);
		EngineOffer offer = (await catalog.GetOffersAsync()).Offers.Single(static offer => offer.Engine.Id == EngineIds.Trngce);

		Assert.AreEqual(EngineAvailability.DownloadSeparately, offer.Availability);
		Assert.IsFalse(offer.CanCreate);
		Assert.AreEqual(0, remote.Lists, "A package that is downloaded separately is not one the remote source has.");

		string file = WritePackage("TRNGCE.zip", """{ "formatVersion": 1, "id": "trngce", "version": "1.0.2" }""");

		_ = await catalog.InstallFromFileAsync(file);
		offer = (await catalog.GetOffersAsync()).Offers.Single(static offer => offer.Engine.Id == EngineIds.Trngce);

		Assert.AreEqual(EngineAvailability.Installed, offer.Availability);
		Assert.IsTrue(offer.CanCreate);
	}

	[TestMethod]
	public async Task TheBundledSourceOffersAPackageForEveryEngineOfTheShippedPresetsFolder()
	{
		// The file names in the catalog are the ones of the folder that ships with the IDE.
		IReadOnlyList<EnginePackage> packages = await new BundledPackageSource(s_catalog, Path.Combine(RepositoryResources.TemplatesDirectory, "Presets")).ListAsync();

		CollectionAssert.AreEquivalent(EngineIds.All.Where(static id => !s_catalog.Get(id).Install.DownloadedSeparately).ToArray(), packages.Select(static package => package.Engine).ToArray());
	}

	[TestMethod]
	[DynamicData(nameof(EngineIdRows))]
	public void EveryArchiveThatAnEngineInstallsFromIsInTheShippedTemplatesFolder(string engineId)
	{
		EngineDefinition engine = s_catalog.Get(engineId);
		string templates = RepositoryResources.TemplatesDirectory;
		string[] package = engine.Install.DownloadedSeparately ? [] : [Path.Combine("Presets", engine.Install.PresetArchive)];
		string[] files = [.. package, .. engine.Install.Layers, .. engine.Install.FlepArchive is { } flep ? [flep] : Array.Empty<string>(), engine.Install.LauncherIcon];

		foreach (string file in files)
			Assert.IsTrue(File.Exists(Path.Combine(templates, file)), engineId + ": " + file);
	}

	[TestMethod]
	public void OnlyAnEngineWithAFlepComponentNamesTheArchiveOfIt()
	{
		foreach (EngineDefinition engine in s_catalog.Engines)
			Assert.AreEqual(engine.Features.Flep, engine.Install.FlepArchive is not null, engine.Id);
	}

	[TestMethod]
	public async Task AnIndexNamesTheHashOfEachPackageAndTheSourceChecksIt()
	{
		string presets = Path.Combine(Root, "Presets");
		string package = Zips.Write(Path.Combine(presets, "TEN.zip"), "content", "Engine/a.txt");
		string hash = await PackageVerifier.ComputeSha256Async(package);

		File.WriteAllText(Path.Combine(presets, PackageFiles.IndexFileName), Index(("ten", "1.7.2", "TEN.zip", hash.ToUpperInvariant(), "About **TEN**")));

		var source = new BundledPackageSource(s_catalog, presets);
		EnginePackage listed = (await source.ListAsync()).Single();

		Assert.AreEqual(EngineIds.Ten, listed.Engine);
		Assert.AreEqual(new Version(1, 7, 2), listed.Version);
		Assert.AreEqual(hash, listed.Sha256, "The hash is kept in lowercase");
		Assert.AreEqual("About **TEN**", listed.AboutMarkdown);
		Assert.AreEqual(package, await source.AcquireAsync(listed));
	}

	[TestMethod]
	public async Task AChangedPackageDoesNotMatchTheHashOfTheIndex()
	{
		string presets = Path.Combine(Root, "Presets");
		string package = Zips.Write(Path.Combine(presets, "TEN.zip"), "content", "Engine/a.txt");
		string hash = await PackageVerifier.ComputeSha256Async(package);

		File.WriteAllText(Path.Combine(presets, PackageFiles.IndexFileName), Index(("ten", null, "TEN.zip", hash, null)));

		var source = new BundledPackageSource(s_catalog, presets);
		EnginePackage listed = (await source.ListAsync()).Single();

		File.AppendAllText(package, "tampered");

		PackageException exception = await Assert.ThrowsExceptionAsync<PackageException>(() => source.AcquireAsync(listed));

		Assert.AreEqual(PackageProblem.HashMismatch, exception.Problem);
	}

	[TestMethod]
	public async Task AMissingPackageFileIsReported()
	{
		string presets = Path.Combine(Root, "Presets");
		_ = Directory.CreateDirectory(presets);

		var package = new EnginePackage { Engine = EngineIds.Ten, FilePath = Path.Combine(presets, "TEN.zip"), SourceName = "Bundled" };

		PackageException exception = await Assert.ThrowsExceptionAsync<PackageException>(() => new BundledPackageSource(s_catalog, presets).AcquireAsync(package));

		Assert.AreEqual(PackageProblem.FileUnreadable, exception.Problem);
	}

	[TestMethod]
	public void TheIndexLeavesOutAnEngineThatThisVersionDoesNotKnowAndTheSecondPackageOfAnEngine()
	{
		string hash = new('a', 64);
		string text = Index(("ten", null, "a.zip", hash, null), ("future-engine", null, "b.zip", hash, null), ("ten", null, "c.zip", hash, null));

		IReadOnlyList<EnginePackage> packages = EnginePackageIndex.Parse(text, Path.Combine(Root, "packages.json"), s_catalog, "Test");

		Assert.AreEqual(1, packages.Count);
		Assert.AreEqual(Path.Combine(Root, "a.zip"), packages[0].FilePath);
	}

	[TestMethod]
	[DataRow("../outside.zip")]
	[DataRow(@"C:\outside.zip")]
	[DataRow("sub/../../outside.zip")]
	public void TheIndexRejectsAFileOutsideOfItsFolder(string file)
	{
		string text = Index(("ten", null, file, new string('a', 64), null));

		PackageException exception = Assert.ThrowsException<PackageException>(() => EnginePackageIndex.Parse(text, Path.Combine(Root, "packages.json"), s_catalog, "Test"));

		Assert.AreEqual(PackageProblem.IndexInvalid, exception.Problem);
	}

	[TestMethod]
	[DataRow("")]
	[DataRow("abc")]
	[DataRow("zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz")]
	public void TheIndexRejectsAHashThatIsNotASha256(string hash)
	{
		string text = Index(("ten", null, "a.zip", hash, null));

		PackageException exception = Assert.ThrowsException<PackageException>(() => EnginePackageIndex.Parse(text, Path.Combine(Root, "packages.json"), s_catalog, "Test"));

		Assert.AreEqual(PackageProblem.IndexInvalid, exception.Problem);
	}

	[TestMethod]
	public void TheIndexRejectsAVersionThatIsNotAVersion()
	{
		string text = Index(("ten", "one point seven", "a.zip", new string('a', 64), null));

		PackageException exception = Assert.ThrowsException<PackageException>(() => EnginePackageIndex.Parse(text, Path.Combine(Root, "packages.json"), s_catalog, "Test"));

		Assert.AreEqual(PackageProblem.IndexInvalid, exception.Problem);
	}

	[TestMethod]
	public void TheIndexOfANewerFormatIsReportedAsThat()
	{
		const string text = """{ "formatVersion": 2, "packages": [] }""";

		PackageException exception = Assert.ThrowsException<PackageException>(() => EnginePackageIndex.Parse(text, Path.Combine(Root, "packages.json"), s_catalog, "Test"));

		Assert.AreEqual(PackageProblem.UnsupportedIndexVersion, exception.Problem);
	}

	[TestMethod]
	[DataRow("not json")]
	[DataRow("{}")]
	[DataRow("""{ "formatVersion": 1 }""")]
	[DataRow("null")]
	public void AnIndexThatIsNotAnIndexIsReported(string text)
	{
		PackageException exception = Assert.ThrowsException<PackageException>(() => EnginePackageIndex.Parse(text, Path.Combine(Root, "packages.json"), s_catalog, "Test"));

		Assert.AreEqual(PackageProblem.IndexInvalid, exception.Problem);
	}

	[TestMethod]
	public void AnIndexMayHaveMembersThatAFutureVersionAdded()
	{
		string text = """{ "formatVersion": 1, "somethingNew": true, "packages": [ { "id": "ten", "file": "a.zip", "sha256": "%HASH%", "signature": "x" } ] }""".Replace("%HASH%", new string('b', 64), StringComparison.Ordinal);

		Assert.AreEqual(1, EnginePackageIndex.Parse(text, Path.Combine(Root, "packages.json"), s_catalog, "Test").Count);
	}

	[TestMethod]
	public async Task TheFileSourceReadsTheManifestOfThePackage()
	{
		string file = WritePackage("my-package.zip", """{ "formatVersion": 1, "id": "trng", "version": "1.3.0.5", "about": "# TRNG" }""");
		var source = new FilePackageSource(s_catalog, file);

		EnginePackage package = (await source.ListAsync()).Single();

		Assert.AreEqual(EngineIds.Trng, package.Engine);
		Assert.AreEqual(new Version(1, 3, 0, 5), package.Version);
		Assert.AreEqual("# TRNG", package.AboutMarkdown);
		Assert.AreEqual(file, await source.AcquireAsync(package));
	}

	[TestMethod]
	public async Task ThePackageOfAFileHasNoOtherSourceNameThanFile()
	{
		string file = WritePackage("p.zip", """{ "id": "ten", "version": "1.0" }""");

		EnginePackage package = (await new FilePackageSource(s_catalog, file).ListAsync()).Single();

		Assert.AreEqual("File", package.SourceName);
		Assert.IsNull(package.AboutMarkdown);
	}

	[TestMethod]
	public async Task AFileWithoutAManifestIsNotAPackage()
	{
		string file = Zips.Write(Path.Combine(Root, "none.zip"), "x", "Engine/a.txt");

		PackageException exception = await Assert.ThrowsExceptionAsync<PackageException>(() => new FilePackageSource(s_catalog, file).ListAsync());

		Assert.AreEqual(PackageProblem.ManifestMissing, exception.Problem);
	}

	[TestMethod]
	public async Task AManifestForAnEngineThatThisVersionDoesNotKnowIsReported()
	{
		string file = WritePackage("p.zip", """{ "id": "future-engine", "version": "1.0" }""");

		PackageException exception = await Assert.ThrowsExceptionAsync<PackageException>(() => new FilePackageSource(s_catalog, file).ListAsync());

		Assert.AreEqual(PackageProblem.UnknownEngine, exception.Problem);
	}

	[TestMethod]
	[DataRow("""{ "id": "ten", "version": "seven" }""")]
	[DataRow("""{ "id": "ten" }""")]
	[DataRow("""{ "version": "1.0" }""")]
	[DataRow("""{ "formatVersion": 9, "id": "ten", "version": "1.0" }""")]
	[DataRow("not json")]
	public async Task AnInvalidManifestIsReported(string manifest)
	{
		string file = WritePackage("p.zip", manifest);

		PackageException exception = await Assert.ThrowsExceptionAsync<PackageException>(() => new FilePackageSource(s_catalog, file).ListAsync());

		Assert.AreEqual(PackageProblem.ManifestInvalid, exception.Problem);
	}

	[TestMethod]
	public async Task AFileThatIsNotAZipIsReported()
	{
		string file = Path.Combine(Root, "broken.zip");
		File.WriteAllText(file, "this is not a zip file");

		PackageException exception = await Assert.ThrowsExceptionAsync<PackageException>(() => new FilePackageSource(s_catalog, file).ListAsync());

		Assert.AreEqual(PackageProblem.NotAnArchive, exception.Problem);
	}

	[TestMethod]
	public async Task AFileThatIsNotThereIsReported()
	{
		PackageException exception = await Assert.ThrowsExceptionAsync<PackageException>(() => new FilePackageSource(s_catalog, Path.Combine(Root, "missing.zip")).ListAsync());

		Assert.AreEqual(PackageProblem.FileUnreadable, exception.Problem);
	}

	[TestMethod]
	public async Task TheSha256IsComputedOverTheWholeFile()
	{
		string file = Path.Combine(Root, "data.bin");
		File.WriteAllText(file, "abc");

		// SHA-256 of "abc".
		Assert.AreEqual("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", await PackageVerifier.ComputeSha256Async(file));
	}

	[TestMethod]
	public async Task TheVersionOfATombEnginePackageIsTheFileVersionOfItsExecutable()
	{
		string package = WriteExecutablePackage("TEN.zip", "Engine/Bin/x64/TombEngine.exe", fileVersion: "1.7.2.0", productVersion: "1.7.2");

		Version? version = await ReadVersionAsync(EngineIds.Ten, package);

		Assert.AreEqual(new Version(1, 7, 2, 0), version);
	}

	[TestMethod]
	public async Task TheVersionOfATrxPackageIsReadWithTheTrxRules()
	{
		string package = WriteExecutablePackage("TR1.zip", "Engine/TRX.exe", fileVersion: "1.0.0.0", productVersion: "TRX 1.12.3");

		Version? version = await ReadVersionAsync(EngineIds.Tr1x, package);

		Assert.AreEqual(new Version(1, 12, 3), version);
	}

	[TestMethod]
	public async Task TheVersionOfATrngPackageIsReadFromItsLibrary()
	{
		string package = WriteExecutablePackage("TRNG.zip", "Engine/Tomb_NextGeneration.dll", fileVersion: "1.0.0.0", productVersion: FixtureProjects.TrngProductVersion);

		Version? version = await ReadVersionAsync(EngineIds.Trng, package);

		Assert.AreEqual(new Version(1, 3, 0, 5), version);
	}

	[TestMethod]
	public async Task AnEngineWithAConstantVersionNeedsNoFileInThePackage()
	{
		string package = Zips.Write(Path.Combine(Root, "TR4.zip"), "x", "Engine/tomb4.exe");

		Assert.AreEqual(new Version(1, 0), await ReadVersionAsync(EngineIds.Trle, package));
	}

	[TestMethod]
	public async Task AVersionThatTheSourceNamedIsNotReadAgain()
	{
		var package = new EnginePackage { Engine = EngineIds.Ten, Version = new Version(9, 9), FilePath = Path.Combine(Root, "not-there.zip"), SourceName = "Test" };

		Version? version = await new PackageVersionReader(new ToolkitArchiveExtractor()).ReadAsync(package, s_catalog.Get(EngineIds.Ten));

		Assert.AreEqual(new Version(9, 9), version);
	}

	[TestMethod]
	public async Task APackageWithoutTheFileThatCarriesTheVersionHasNone()
	{
		string package = Zips.Write(Path.Combine(Root, "TEN.zip"), "x", "Engine/Scripts/Gameflow.lua");

		Assert.IsNull(await ReadVersionAsync(EngineIds.Ten, package));
	}

	[TestMethod]
	public async Task TheVersionOfTheShippedTombEnginePackageCanBeRead()
	{
		// The one case that reads a real executable out of a package that ships with the IDE.
		string package = Path.Combine(RepositoryResources.TemplatesDirectory, "Presets", "TEN.zip");

		Version? version = await ReadVersionAsync(EngineIds.Ten, package);

		Assert.IsNotNull(version);
		Assert.IsTrue(version >= new Version(1, 0, 9), version.ToString());
	}

	// A remote source that has no packages and counts how often it is asked.
	private sealed class CountingRemoteSource : IEnginePackageSource
	{
		public int Lists { get; private set; }

		public string Name => "Remote";

		public Task<IReadOnlyList<EnginePackage>> ListAsync(CancellationToken cancellationToken = default)
		{
			Lists++;

			return Task.FromResult<IReadOnlyList<EnginePackage>>([]);
		}

		public Task<string> AcquireAsync(EnginePackage package, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
			=> throw new PackageException(PackageProblem.SourceUnavailable, null, "The remote source has no packages.");
	}

	private string WritePackage(string name, string manifest)
		=> Zips.Write(Path.Combine(Root, name), [(PackageFiles.ManifestEntryName, manifest), ("Engine/a.txt", "x")]);

	private string WriteExecutablePackage(string name, string entryName, string fileVersion, string productVersion)
	{
		string executable = Path.Combine(Root, "stamped", Path.GetFileName(entryName));

		VersionResource.WriteStampedFile(executable, fileVersion, productVersion);

		return Zips.WriteBytes(Path.Combine(Root, name), [(entryName, File.ReadAllBytes(executable))]);
	}

	private static async Task<Version?> ReadVersionAsync(string engineId, string packageFile)
	{
		var package = new EnginePackage { Engine = engineId, FilePath = packageFile, SourceName = "Test" };

		return await new PackageVersionReader(new ToolkitArchiveExtractor()).ReadAsync(package, s_catalog.Get(engineId));
	}

	private static string Index(params (string Id, string? Version, string File, string Sha256, string? About)[] packages)
	{
		var entries = packages.Select(static package => new Dictionary<string, string?>
		{
			["id"] = package.Id,
			["version"] = package.Version,
			["file"] = package.File,
			["sha256"] = package.Sha256,
			["about"] = package.About
		});

		return JsonSerializer.Serialize(new Dictionary<string, object> { ["formatVersion"] = 1, ["packages"] = entries });
	}
}
