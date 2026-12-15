using TombIDE.Core.EnginePackages;

namespace TombIDE.Core.Tests.EnginePackages;

/// <summary>
/// The packages that an engine update can use (plan step 6.6): the bundled and the installed packages together, the installed one winning when its version is not older, and each package
/// acquired from the source that listed it.
/// </summary>
[TestClass]
public class UpdatePackageSourceTests
{
	private static EnginePackage Package(string engine, string? version, string source)
		=> new() { Engine = engine, Version = version is null ? null : Version.Parse(version), FilePath = source + "-" + engine + ".zip", SourceName = source };

	[TestMethod]
	public async Task TheInstalledPackageWinsWhenItsVersionIsNotOlderAndTheBundledOneOtherwise()
	{
		var bundled = new ListedSource("Bundled", [Package("ten", "2.0.0.0", "Bundled"), Package("trng", null, "Bundled"), Package("tr1x", "1.0.0.0", "Bundled")]);
		var installed = new ListedSource("Installed", [Package("ten", "2.1.0.0", "Installed"), Package("trng", null, "Installed"), Package("tr1x", "0.9.0.0", "Installed")]);

		IReadOnlyList<EnginePackage> packages = await new UpdatePackageSource(bundled, installed).ListAsync();

		Assert.AreEqual("Installed", packages.Single(static package => package.Engine == "ten").SourceName, "A newer installed package wins.");
		Assert.AreEqual("Installed", packages.Single(static package => package.Engine == "trng").SourceName, "Neither names a version: the one that the user installed on purpose wins.");
		Assert.AreEqual("Bundled", packages.Single(static package => package.Engine == "tr1x").SourceName, "An older installed package does not replace the bundled one.");
	}

	[TestMethod]
	public async Task AnInstalledPackageOfAnEngineWithoutABundledOneIsListedAndASourceThatCannotBeReadIsLeftOut()
	{
		var bundled = new ListedSource("Bundled", [Package("ten", "2.0.0.0", "Bundled")]);
		var installed = new ListedSource("Installed", [Package("tr2x", "1.2.0.0", "Installed")]);

		IReadOnlyList<EnginePackage> both = await new UpdatePackageSource(bundled, installed).ListAsync();

		CollectionAssert.AreEquivalent(new[] { "ten", "tr2x" }, both.Select(static package => package.Engine).ToArray());

		IReadOnlyList<EnginePackage> onlyBundled = await new UpdatePackageSource(bundled, new BrokenSource()).ListAsync();

		CollectionAssert.AreEqual(new[] { "ten" }, onlyBundled.Select(static package => package.Engine).ToArray());
	}

	[TestMethod]
	public async Task APackageIsAcquiredFromTheSourceThatListedIt()
	{
		var bundled = new ListedSource("Bundled", [Package("ten", "2.0.0.0", "Bundled")]);
		var installed = new ListedSource("Installed", [Package("tr2x", "1.2.0.0", "Installed")]);
		var source = new UpdatePackageSource(bundled, installed);

		string fromBundled = await source.AcquireAsync(Package("ten", "2.0.0.0", "Bundled"));
		string fromInstalled = await source.AcquireAsync(Package("tr2x", "1.2.0.0", "Installed"));

		Assert.AreEqual("Bundled:Bundled-ten.zip", fromBundled);
		Assert.AreEqual("Installed:Installed-tr2x.zip", fromInstalled);
	}

	private sealed class ListedSource(string name, IReadOnlyList<EnginePackage> packages) : IEnginePackageSource
	{
		public string Name => name;

		public Task<IReadOnlyList<EnginePackage>> ListAsync(CancellationToken cancellationToken = default)
			=> Task.FromResult(packages);

		public Task<string> AcquireAsync(EnginePackage package, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
			=> Task.FromResult(name + ":" + package.FilePath);
	}

	private sealed class BrokenSource : IEnginePackageSource
	{
		public string Name => "Installed";

		public Task<IReadOnlyList<EnginePackage>> ListAsync(CancellationToken cancellationToken = default)
			=> throw new PackageException(PackageProblem.SourceUnavailable, null, "cannot be read");

		public Task<string> AcquireAsync(EnginePackage package, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
			=> throw new PackageException(PackageProblem.SourceUnavailable, null, "cannot be read");
	}
}
