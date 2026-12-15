using Nickelony.Toolkit.ArchiveExtraction;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using TombIDE.Core;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Engines;
using TombIDE.Core.Extraction;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.EngineUpdate;

/// <summary>
/// The engine update (plan step 3.6) on generated projects and packages: the files that are replaced, deleted, kept and added (the file rules of the legacy update services, which the
/// characterization tests pin, now run through Core), the status for every version case, the preflight check, the backup, and the recovery of a failed update. The programs of the project
/// and the process list are fakes; nothing is started.
/// </summary>
[TestClass]
public class EngineUpdateServiceTests
{
	private static readonly Dictionary<string, UpdateExpectation> s_expected = ExpectedResults.Load<Dictionary<string, UpdateExpectation>>("engine-update.json");
	private static readonly Dictionary<string, UpdateGate?> s_gates = ExpectedResults.Load<Dictionary<string, UpdateGate?>>("engine-update-gates.json");

	public static IEnumerable<object[]> ScenarioKeys
		=> s_expected.Keys.Select(static key => new object[] { key });

	public static IEnumerable<object[]> GatedEngines
		=> s_gates.Where(static pair => pair.Value is not null).Select(static pair => new object[] { pair.Key });

	public static IEnumerable<object[]> UngatedEngines
		=> s_gates.Where(static pair => pair.Value is null).Select(static pair => new object[] { pair.Key });

	private FixtureWorkspace _workspace = null!;
	private FakeVersions _versions = null!;
	private FakeProbe _probe = null!;
	private RecordingQuirks _quirks = null!;
	private IdeResources _resources = null!;
	private ToolkitArchiveExtractor _extractor = null!;

	[TestInitialize]
	public void CreateWorkspace()
	{
		_workspace = new FixtureWorkspace();
		_versions = new FakeVersions();
		_probe = new FakeProbe();
		_quirks = new RecordingQuirks();
		_extractor = new ToolkitArchiveExtractor();
		_resources = new IdeResources(_workspace.PathOf("ide/Templates"), _workspace.PathOf("ide/Assets"), RepositoryResources.TenApiDirectory);
	}

	[TestCleanup]
	public void DeleteWorkspace()
		=> _workspace.Dispose();

	private static string PackageName(string engineId) => engineId switch
	{
		EngineIds.Ten => "TEN.zip",
		EngineIds.Tr1x => "TR1.zip",
		EngineIds.Tr2x => "TR2X.zip",
		_ => "TR3X.zip"
	};

	private (FixtureProject Fixture, Project Project, FakeSource Source) CreateProject(string engineId, bool seed = true)
	{
		FixtureProject fixture = _workspace.CreateProject(engineId);
		Project project = Documents.ProjectOf(fixture);

		if (seed)
			FixtureContent.SeedForUpdate(fixture);

		FixtureContent.CreateUpdatePackages(_workspace.PathOf("ide/Templates/Presets"), _workspace.PathOf("ide/Templates/Shared"));

		return (fixture, project, new FakeSource(new EnginePackage { Engine = engineId, Version = new Version(1, 7, 2), FilePath = _workspace.PathOf("ide/Templates/Presets/" + PackageName(engineId)), SourceName = "Fake" }));
	}

	private EngineUpdateService CreateService(IEngineQuirkProvider? quirks = null, TimeProvider? time = null)
		=> new(EngineCatalog.BuiltIn, _extractor, quirks ?? _quirks, _resources, _probe, _versions, time);

	private async Task<EngineUpdateStatus> StatusAsync(EngineUpdateService service, Project project, FakeSource source, Version installed, Version? latest = null)
	{
		_versions.Installed = installed;
		source.Package = source.Package with { Version = latest ?? new Version(1, 7, 2) };

		return await service.GetStatusAsync(project, source);
	}

	private static Dictionary<string, string> Contents(string root)
		=> Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).ToDictionary(file => Path.GetRelativePath(root, file), File.ReadAllText, StringComparer.OrdinalIgnoreCase);

	[TestMethod]
	[DynamicData(nameof(ScenarioKeys))]
	public async Task TheUpdateReplacesDeletesAndKeepsTheExpectedFiles(string key)
	{
		// The file rules of the legacy update services (research items 56 to 59), pinned by the characterization tests, through Core. A key with a version crossing is a TEN update from 1.5.
		string engineId = key.Split(':')[0];
		(FixtureProject fixture, Project project, FakeSource source) = CreateProject(engineId);
		EngineUpdateService service = CreateService();
		Version installed = engineId == EngineIds.Ten ? new Version(1, 5, 0) : new Version(1, 12, 3);
		Version latest = engineId == EngineIds.Ten ? (key.EndsWith("crossing-1.6", StringComparison.Ordinal) ? new Version(1, 7, 2) : new Version(1, 5, 4)) : new Version(1, 13, 0);

		_versions.Installed = installed;

		EngineUpdateStatus status = await StatusAsync(service, project, source, installed, latest);

		Assert.AreEqual(EngineUpdateState.Available, status.State);

		EngineUpdateResult result = await service.UpdateAsync(project, status, source);

		Assert.AreEqual(installed, result.From);
		Assert.AreEqual(latest, result.To);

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
	[DynamicData(nameof(GatedEngines))]
	public async Task TheOldestVersionThatMayBeUpdatedIsFixedPerEngine(string engineId)
	{
		// Item 57, through the rules in the engine record.
		UpdateGate gate = s_gates[engineId]!;
		(_, Project project, FakeSource source) = CreateProject(engineId);
		EngineUpdateService service = CreateService();

		_versions.Installed = new Version(gate.Minimum);

		Assert.AreEqual(EngineUpdateState.Available, (await StatusAsync(service, project, source, _versions.Installed, new Version(9, 0))).State, "minimum");

		_versions.Installed = new Version(gate.BelowMinimum);

		EngineUpdateStatus below = await StatusAsync(service, project, source, _versions.Installed, new Version(9, 0));

		Assert.AreEqual(EngineUpdateState.Blocked, below.State);
		Assert.AreEqual(project.Engine.Update?.BelowMinimumReason, below.BlockReason);
		Assert.IsFalse(below.CanApply);

		_versions.Installed = InstalledVersionReader.Unknown;

		Assert.AreEqual(EngineUpdateState.Blocked, (await StatusAsync(service, project, source, _versions.Installed, new Version(9, 0))).State, "unreadable installed version");
	}

	[TestMethod]
	[DynamicData(nameof(UngatedEngines))]
	public async Task AnEngineWithoutUpdateRulesHasNoUpdate(string engineId)
	{
		// Item 56: only Tomb Engine and the TRX engines have an update.
		(_, Project project, FakeSource source) = CreateProject(engineId, seed: false);
		EngineUpdateService service = CreateService();

		EngineUpdateStatus status = await service.GetStatusAsync(project, source);

		Assert.AreEqual(EngineUpdateState.NotSupported, status.State);
		Assert.IsFalse(status.CanApply);

		EngineUpdateException exception = await Assert.ThrowsExceptionAsync<EngineUpdateException>(() => service.UpdateAsync(project, status, source));

		Assert.AreEqual(EngineUpdateProblem.NotSupported, exception.Problem);
	}

	[TestMethod]
	public async Task TheStatusComparesTheInstalledVersionWithTheLatestPackage()
	{
		(_, Project project, FakeSource source) = CreateProject(EngineIds.Ten);
		EngineUpdateService service = CreateService();

		_versions.Installed = new Version(1, 5, 0);

		EngineUpdateStatus older = await StatusAsync(service, project, source, _versions.Installed, new Version(1, 7, 2));

		Assert.AreEqual(EngineUpdateState.Available, older.State);
		Assert.AreEqual(new Version(1, 7, 2), older.Latest);
		Assert.IsTrue(older.CanApply);
		CollectionAssert.AreEqual(
			new[] { "Engine/Bin/", "Engine/Shaders/", "Engine/Scripts/Engine/", "Engine/Scripts/SystemStrings.lua", "Engine/Scripts/Settings.lua" },
			older.ReplacedPaths.ToArray(),
			"The update from 1.5 to 1.7 crosses 1.6 and replaces Settings.lua too");

		_versions.Installed = new Version(1, 7, 2);

		EngineUpdateStatus same = await StatusAsync(service, project, source, _versions.Installed, new Version(1, 7, 2));

		Assert.AreEqual(EngineUpdateState.UpToDate, same.State);
		Assert.IsTrue(same.CanApply, "An update that is applied again (Reapply Engine Update)");
		Assert.AreEqual(4, same.ReplacedPaths.Count);

		_versions.Installed = new Version(1, 8, 0);

		EngineUpdateStatus newer = await StatusAsync(service, project, source, _versions.Installed, new Version(1, 7, 2));

		Assert.AreEqual(EngineUpdateState.NewerThanPackage, newer.State);
		Assert.IsFalse(newer.CanApply);
	}

	[TestMethod]
	public async Task ASourceWithoutThePackage_OrAFailingSource_IsPackageUnavailable()
	{
		(_, Project project, FakeSource source) = CreateProject(EngineIds.Ten);
		EngineUpdateService service = CreateService();

		_versions.Installed = new Version(1, 5, 0);
		source.Package = source.Package with { Engine = EngineIds.Tr1x };

		Assert.AreEqual(EngineUpdateState.PackageUnavailable, (await service.GetStatusAsync(project, source)).State);

		source.ListThrows = new PackageException(PackageProblem.FileUnreadable, null, "The index cannot be read.");

		EngineUpdateStatus failing = await service.GetStatusAsync(project, source);

		Assert.AreEqual(EngineUpdateState.PackageUnavailable, failing.State);
		Assert.IsFalse(failing.CanApply);
	}

	[TestMethod]
	public async Task TheSettingsFileOfTheEngineIsReplacedWhenTheUpdateCrosses16_EvenWhenAFileOfTheSameNameComesFirstInThePackage()
	{
		// The legacy update took the first entry of the package that was called Settings.lua, wherever it was; the first one was a file of the engine scripts, and the one next to the script of
		// the author was not replaced. The rules name the path, so the right file is.
		(FixtureProject fixture, Project project, FakeSource source) = CreateProject(EngineIds.Ten);
		EngineUpdateService service = CreateService();

		_ = Zips.Write(source.Package.FilePath, "new", "Engine/Scripts/Engine/PhotoMode/Settings.lua", "Engine/Scripts/Settings.lua", "Engine/Scripts/Strings.lua", "Engine/Bin/x64/TombEngine.exe", "Engine/Shaders/Bin/compiled.bin");

		EngineUpdateStatus status = await StatusAsync(service, project, source, new Version(1, 5, 0), new Version(1, 7, 2));

		_ = await service.UpdateAsync(project, status, source);

		Assert.AreEqual("new", File.ReadAllText(fixture.Absolute("Engine/Scripts/Settings.lua")));
		Assert.AreEqual("mine", File.ReadAllText(fixture.Absolute("Engine/Scripts/Strings.lua")));
	}

	[TestMethod]
	public async Task TheBackupHoldsTheFilesThatTheUpdateReplacedAndDeleted_AndNothingTheUserOwns()
	{
		(FixtureProject fixture, Project project, FakeSource source) = CreateProject(EngineIds.Ten);
		var time = new FixedTime(new DateTimeOffset(2026, 11, 27, 3, 4, 5, TimeSpan.Zero));
		EngineUpdateService service = CreateService(time: time);

		_versions.Installed = new Version(1, 5, 0);

		EngineUpdateStatus status = await StatusAsync(service, project, source, _versions.Installed);
		EngineUpdateResult result = await service.UpdateAsync(project, status, source);

		Assert.AreEqual(fixture.Absolute("_UPDATE_BACKUP/2026-11-27 03-04-05 from 1.5.0"), result.BackupFolder);

		Dictionary<string, string> backup = Contents(result.BackupFolder);

		Assert.AreEqual("old", backup[@"Engine\Bin\x64\TombEngine.exe"]);
		Assert.IsFalse(backup.ContainsKey(@"Engine\Bin\x64\stale.dll"), "A file that the update leaves alone is not backed up");
		Assert.AreEqual("old", backup[@"Engine\Shaders\Bin\compiled.bin"], "A folder that is deleted first is backed up whole");
		Assert.AreEqual("old", backup[@"Engine\Scripts\Engine\Removed.lua"]);
		Assert.AreEqual("old", backup[@"Engine\Scripts\SystemStrings.lua"]);
		Assert.IsFalse(backup.ContainsKey(@"Engine\Scripts\Gameflow.lua"), "A file that the update does not touch is not backed up");
		Assert.IsFalse(backup.ContainsKey(@"Engine\Audio\Existing.wav"));
		Assert.IsFalse(backup.ContainsKey(@"Engine\Bin\x64\external.dll"), "A file that did not exist is not in the backup");
	}

	[TestMethod]
	public async Task TwoUpdatesInTheSameSecondGetFoldersOfTheirOwn()
	{
		(_, Project project, FakeSource source) = CreateProject(EngineIds.Ten);
		var time = new FixedTime(new DateTimeOffset(2026, 11, 27, 3, 4, 5, TimeSpan.Zero));
		EngineUpdateService service = CreateService(time: time);

		_versions.Installed = new Version(1, 7, 2);

		EngineUpdateStatus status = await StatusAsync(service, project, source, _versions.Installed);
		EngineUpdateResult first = await service.UpdateAsync(project, status, source);
		EngineUpdateResult second = await service.UpdateAsync(project, status, source);

		Assert.AreNotEqual(first.BackupFolder, second.BackupFolder);
		Assert.IsTrue(Directory.Exists(first.BackupFolder));
		Assert.IsTrue(Directory.Exists(second.BackupFolder));
	}

	[TestMethod]
	public async Task ABackupThatIsThereUnderTheSameName_IsNeverWrittenIntoOrDeleted()
	{
		(FixtureProject fixture, Project project, FakeSource source) = CreateProject(EngineIds.Ten);
		var time = new FixedTime(new DateTimeOffset(2026, 11, 27, 3, 4, 5, TimeSpan.Zero));
		string other = fixture.Absolute("_UPDATE_BACKUP/2026-11-27 03-04-05 from 1.5.0");

		// The backup of another update in the same second, still being made.
		_ = Directory.CreateDirectory(Path.Combine(other, "Engine"));
		File.WriteAllText(Path.Combine(other, "Engine", "marker.txt"), "other");

		_versions.Installed = new Version(1, 5, 0);

		EngineUpdateService service = CreateService(time: time);
		EngineUpdateStatus status = await StatusAsync(service, project, source, _versions.Installed);
		EngineUpdateResult result = await service.UpdateAsync(project, status, source);

		Assert.AreEqual(other + " (2)", result.BackupFolder);
		CollectionAssert.AreEqual(new[] { @"Engine\marker.txt" }, Contents(other).Keys.ToArray(), "The other backup gets no file of this one");

		var failing = new EngineUpdateService(EngineCatalog.BuiltIn, new FailingExtractor(_extractor, failOnCall: 2), _quirks, _resources, _probe, _versions, time);
		EngineUpdateException exception = await Assert.ThrowsExceptionAsync<EngineUpdateException>(() => failing.UpdateAsync(project, status, source));

		Assert.IsTrue(exception.IsRestored);
		Assert.AreEqual("other", File.ReadAllText(Path.Combine(other, "Engine", "marker.txt")), "Undoing an update deletes only its own backup");
		Assert.IsTrue(Directory.Exists(other + " (2)"), "The backup of the update that succeeded stays");
		CollectionAssert.AreEquivalent(new[] { other, other + " (2)" }, Directory.GetDirectories(fixture.Absolute("_UPDATE_BACKUP")), "No incomplete backup is left");
	}

	[TestMethod]
	public async Task AHiddenFileThatTheUpdateReplaces_IsReplaced_AndPutBackWhenTheUpdateFails()
	{
		(FixtureProject fixture, Project project, FakeSource source) = CreateProject(EngineIds.Ten);
		string executable = fixture.Absolute("Engine/Bin/x64/TombEngine.exe");

		File.SetAttributes(executable, FileAttributes.Hidden);
		_versions.Installed = new Version(1, 5, 0);

		var failing = new EngineUpdateService(EngineCatalog.BuiltIn, new FailingExtractor(_extractor, failOnCall: 2), _quirks, _resources, _probe, _versions);
		EngineUpdateStatus status = await StatusAsync(failing, project, source, _versions.Installed);
		EngineUpdateException exception = await Assert.ThrowsExceptionAsync<EngineUpdateException>(() => failing.UpdateAsync(project, status, source));

		Assert.IsTrue(exception.IsRestored, "The hidden file was replaced and is put back");
		Assert.AreEqual("old", File.ReadAllText(executable));

		File.SetAttributes(executable, FileAttributes.Hidden);

		EngineUpdateResult result = await CreateService().UpdateAsync(project, status, source);

		Assert.AreNotEqual("old", File.ReadAllText(executable));
		Assert.AreEqual("old", File.ReadAllText(Path.Combine(result.BackupFolder, @"Engine\Bin\x64\TombEngine.exe")));
	}

	[TestMethod]
	public async Task APackageWithNothingForAFolderThatIsDeletedFirst_IsRefusedBeforeAnythingIsWritten()
	{
		(FixtureProject fixture, Project project, FakeSource source) = CreateProject(EngineIds.Ten);
		EngineUpdateService service = CreateService();

		_versions.Installed = new Version(1, 5, 0);

		EngineUpdateStatus status = await StatusAsync(service, project, source, _versions.Installed);

		// A package of a release that has no engine scripts (renamed in the release, or a package that was put together by hand).
		_ = Zips.Write(source.Package.FilePath, "new", "Engine/Bin/x64/TombEngine.exe", "Engine/Shaders/Bin/compiled.bin");

		Dictionary<string, string> before = Contents(fixture.Root);
		EngineUpdateException exception = await Assert.ThrowsExceptionAsync<EngineUpdateException>(() => service.UpdateAsync(project, status, source));

		Assert.AreEqual(EngineUpdateProblem.PackageUnusable, exception.Problem);
		StringAssert.Contains(exception.Message, "Scripts");
		CollectionAssert.AreEquivalent(before.ToArray(), Contents(fixture.Root).ToArray(), "Nothing is deleted or written");
		Assert.IsFalse(Directory.Exists(fixture.Absolute("_UPDATE_BACKUP")));
	}

	[TestMethod]
	public async Task AnUpdateThatFailsWhileReplacing_PutsEveryFileBack_AndRemovesItsBackup()
	{
		(FixtureProject fixture, Project project, FakeSource source) = CreateProject(EngineIds.Ten);
		EngineUpdateService service = CreateService();

		_versions.Installed = new Version(1, 5, 0);

		EngineUpdateStatus status = await StatusAsync(service, project, source, _versions.Installed);
		Dictionary<string, string> before = Contents(fixture.Root);
		string[] foldersBefore = [.. Directory.EnumerateDirectories(fixture.Root, "*", SearchOption.AllDirectories).Select(folder => Path.GetRelativePath(fixture.Root, folder)).Order()];

		// The package is extracted and the first layer fails: the files of the package are already in place.
		var failing = new FailingExtractor(_extractor, failOnCall: 2);
		var failingService = new EngineUpdateService(EngineCatalog.BuiltIn, failing, _quirks, _resources, _probe, _versions);

		EngineUpdateException exception = await Assert.ThrowsExceptionAsync<EngineUpdateException>(() => failingService.UpdateAsync(project, status, source));

		Assert.AreEqual(EngineUpdateProblem.ReplacingFailed, exception.Problem);
		Assert.IsTrue(exception.IsRestored);
		Assert.IsNull(exception.BackupFolder);

		Dictionary<string, string> after = Contents(fixture.Root);

		CollectionAssert.AreEquivalent(before.Keys.ToArray(), after.Keys.ToArray(), "The same files");
		foreach ((string file, string text) in before)
			Assert.AreEqual(text, after[file], file);

		string[] foldersAfter = [.. Directory.EnumerateDirectories(fixture.Root, "*", SearchOption.AllDirectories).Select(folder => Path.GetRelativePath(fixture.Root, folder)).Order()];

		CollectionAssert.AreEqual(foldersBefore, foldersAfter, "The folders that the update made are gone");
		Assert.AreEqual(0, _quirks.AfterUpdateCalls, "The step after the update does not run for an update that failed");
	}

	[TestMethod]
	[DataRow(unchecked((int)0x800700E1), DisplayName = "ERROR_VIRUS_INFECTED")]
	[DataRow(unchecked((int)0x80070020), DisplayName = "sharing violation")]
	public async Task AnUpdateWhoseFileAnotherProgramBlocks_PutsEveryFileBack_AndNamesTheEngineFolderToAllow(int hResult)
	{
		(FixtureProject fixture, Project project, FakeSource source) = CreateProject(EngineIds.Ten);
		EngineUpdateService service = CreateService();

		_versions.Installed = new Version(1, 5, 0);

		EngineUpdateStatus status = await StatusAsync(service, project, source, _versions.Installed);
		Dictionary<string, string> before = Contents(fixture.Root);

		var failing = new FailingExtractor(_extractor, failOnCall: 2, new IOException("held", hResult));
		var failingService = new EngineUpdateService(EngineCatalog.BuiltIn, failing, _quirks, _resources, _probe, _versions);

		EngineUpdateException exception = await Assert.ThrowsExceptionAsync<EngineUpdateException>(() => failingService.UpdateAsync(project, status, source));

		Assert.AreEqual(EngineUpdateProblem.ReplacingBlocked, exception.Problem);
		Assert.IsTrue(exception.IsRestored);
		Assert.AreEqual(project.EngineRoot, exception.BlockedFolder);

		Dictionary<string, string> after = Contents(fixture.Root);

		CollectionAssert.AreEquivalent(before.Keys.ToArray(), after.Keys.ToArray(), "The same files");
	}

	[TestMethod]
	public async Task AnUpdateThatFailsForAnotherReason_IsNotBlocked()
	{
		(FixtureProject _, Project project, FakeSource source) = CreateProject(EngineIds.Ten);
		EngineUpdateService service = CreateService();

		_versions.Installed = new Version(1, 5, 0);

		EngineUpdateStatus status = await StatusAsync(service, project, source, _versions.Installed);
		var failing = new FailingExtractor(_extractor, failOnCall: 2, new IOException("There is not enough space on the disk.", unchecked((int)0x80070070)));
		var failingService = new EngineUpdateService(EngineCatalog.BuiltIn, failing, _quirks, _resources, _probe, _versions);

		EngineUpdateException exception = await Assert.ThrowsExceptionAsync<EngineUpdateException>(() => failingService.UpdateAsync(project, status, source));

		Assert.AreEqual(EngineUpdateProblem.ReplacingFailed, exception.Problem);
		Assert.IsNull(exception.BlockedFolder);
	}

	[TestMethod]
	public async Task ACancellationBeforeTheFilesAreReplaced_ChangesNothing()
	{
		(FixtureProject fixture, Project project, FakeSource source) = CreateProject(EngineIds.Tr1x);
		EngineUpdateService service = CreateService();

		_versions.Installed = new Version(1, 12, 3);

		EngineUpdateStatus status = await StatusAsync(service, project, source, _versions.Installed, new Version(1, 13, 0));
		Dictionary<string, string> before = Contents(fixture.Root);
		using var cancel = new CancellationTokenSource();
		var progress = new ImmediateProgress<EngineUpdateProgress>(step =>
		{
			if (step.Step == EngineUpdateStep.BackingUp)
				cancel.Cancel();
		});

		await Cancellation.ExpectAsync(() => service.UpdateAsync(project, status, source, progress, cancel.Token));

		Dictionary<string, string> after = Contents(fixture.Root);

		CollectionAssert.AreEquivalent(before.Keys.ToArray(), after.Keys.ToArray());
		Assert.IsFalse(Directory.Exists(fixture.Absolute("_UPDATE_BACKUP")) && Directory.EnumerateFileSystemEntries(fixture.Absolute("_UPDATE_BACKUP")).Any(), "The partial backup is deleted");
	}

	[TestMethod]
	public async Task TheProgressGoesThroughTheStepsInOrder()
	{
		(_, Project project, FakeSource source) = CreateProject(EngineIds.Ten);
		EngineUpdateService service = CreateService();

		_versions.Installed = new Version(1, 5, 0);

		EngineUpdateStatus status = await StatusAsync(service, project, source, _versions.Installed);
		var steps = new List<EngineUpdateProgress>();

		_ = await service.UpdateAsync(project, status, source, new ImmediateProgress<EngineUpdateProgress>(steps.Add));

		CollectionAssert.AreEqual(
			new[] { EngineUpdateStep.Checking, EngineUpdateStep.Acquiring, EngineUpdateStep.BackingUp, EngineUpdateStep.Replacing, EngineUpdateStep.Finishing },
			steps.Select(static step => step.Step).Distinct().ToArray());
		Assert.AreEqual(1.0, steps[^1].Fraction);
		CollectionAssert.AreEqual(steps.Select(static step => step.Fraction).Order().ToArray(), steps.Select(static step => step.Fraction).ToArray(), "The fraction never goes back: " + string.Join(" ", steps.Select(static step => step.Step + "=" + step.Fraction.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture))));
	}

	[TestMethod]
	public async Task ARunningGameBlocksTheUpdate_AndNothingIsChanged()
	{
		(FixtureProject fixture, Project project, FakeSource source) = CreateProject(EngineIds.Ten);
		EngineUpdateService service = CreateService();

		_versions.Installed = new Version(1, 5, 0);
		_probe.Running = ["TombEngine.exe", "PLAY.exe"];

		EngineUpdateStatus status = await StatusAsync(service, project, source, _versions.Installed);
		Dictionary<string, string> before = Contents(fixture.Root);

		IReadOnlyList<UpdateBlocker> blockers = await service.CheckPreflightAsync(project, status);

		Assert.AreEqual(new UpdateBlocker(UpdateBlockerKind.GameRunning, "TombEngine.exe, PLAY.exe"), blockers.Single());
		Assert.AreEqual(project.Root, _probe.AskedAbout);

		EngineUpdateException exception = await Assert.ThrowsExceptionAsync<EngineUpdateException>(() => service.UpdateAsync(project, status, source));

		Assert.AreEqual(EngineUpdateProblem.Blocked, exception.Problem);
		Assert.AreEqual(UpdateBlockerKind.GameRunning, exception.Blockers.Single().Kind);
		CollectionAssert.AreEquivalent(before.Keys.ToArray(), Contents(fixture.Root).Keys.ToArray());
		Assert.IsFalse(Directory.Exists(fixture.Absolute("_UPDATE_BACKUP")));
	}

	[TestMethod]
	public async Task AProjectWithoutAnEngineFolder_IsBlocked()
	{
		(FixtureProject fixture, Project project, FakeSource source) = CreateProject(EngineIds.Tr1x, seed: false);
		EngineUpdateService service = CreateService();

		_versions.Installed = new Version(1, 12, 3);
		Directory.Delete(fixture.Absolute("Engine"), recursive: true);

		EngineUpdateStatus status = await StatusAsync(service, project, source, _versions.Installed, new Version(1, 13, 0));
		IReadOnlyList<UpdateBlocker> blockers = await service.CheckPreflightAsync(project, status);

		Assert.AreEqual(UpdateBlockerKind.EngineFolderMissing, blockers.Single().Kind);
	}

	[TestMethod]
	public async Task AFileThatAnotherProgramHasOpen_IsAListedBlocker_TogetherWithTheOthers()
	{
		(FixtureProject fixture, Project project, FakeSource source) = CreateProject(EngineIds.Tr1x);
		EngineUpdateService service = CreateService();

		_versions.Installed = new Version(1, 12, 3);
		_probe.Running = ["TRX.exe"];

		EngineUpdateStatus status = await StatusAsync(service, project, source, _versions.Installed, new Version(1, 13, 0));

		using var locked = new FileStream(fixture.Absolute("Engine/TRX.exe"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

		IReadOnlyList<UpdateBlocker> blockers = await service.CheckPreflightAsync(project, status);

		Assert.AreEqual(2, blockers.Count, "All blockers in one list");
		Assert.AreEqual(UpdateBlockerKind.GameRunning, blockers[0].Kind);
		Assert.AreEqual(new UpdateBlocker(UpdateBlockerKind.FileLocked, Path.Combine("Engine", "TRX.exe")), blockers[1]);
	}

	[TestMethod]
	public async Task AReadOnlyFileThatTheUpdateReplaces_IsNotWritable()
	{
		(FixtureProject fixture, Project project, FakeSource source) = CreateProject(EngineIds.Tr1x);
		EngineUpdateService service = CreateService();
		string exe = fixture.Absolute("Engine/TRX.exe");

		_versions.Installed = new Version(1, 12, 3);

		EngineUpdateStatus status = await StatusAsync(service, project, source, _versions.Installed, new Version(1, 13, 0));

		File.SetAttributes(exe, FileAttributes.ReadOnly);

		try
		{
			IReadOnlyList<UpdateBlocker> blockers = await service.CheckPreflightAsync(project, status);

			Assert.AreEqual(new UpdateBlocker(UpdateBlockerKind.NotWritable, Path.Combine("Engine", "TRX.exe")), blockers.Single());
		}
		finally
		{
			File.SetAttributes(exe, FileAttributes.Normal);
		}
	}

	[TestMethod]
	public async Task AStatusThatCannotBeApplied_IsRefused()
	{
		(_, Project project, FakeSource source) = CreateProject(EngineIds.Ten);
		EngineUpdateService service = CreateService();

		_versions.Installed = new Version(1, 0, 8);

		EngineUpdateStatus blocked = await StatusAsync(service, project, source, _versions.Installed);

		EngineUpdateException exception = await Assert.ThrowsExceptionAsync<EngineUpdateException>(() => service.UpdateAsync(project, blocked, source));

		Assert.AreEqual(EngineUpdateProblem.NotApplicable, exception.Problem);
	}

	[TestMethod]
	public async Task ALayerOfTheIdeThatIsMissing_StopsTheUpdateBeforeAnythingIsChanged()
	{
		(FixtureProject fixture, Project project, FakeSource source) = CreateProject(EngineIds.Ten);
		EngineUpdateService service = CreateService();

		_versions.Installed = new Version(1, 5, 0);

		EngineUpdateStatus status = await StatusAsync(service, project, source, _versions.Installed);

		File.Delete(_workspace.PathOf("ide/Templates/Shared/TEN External DLLs.zip"));

		Dictionary<string, string> before = Contents(fixture.Root);
		EngineUpdateException exception = await Assert.ThrowsExceptionAsync<EngineUpdateException>(() => service.UpdateAsync(project, status, source));

		Assert.AreEqual(EngineUpdateProblem.PackageUnusable, exception.Problem);
		CollectionAssert.AreEquivalent(before.Keys.ToArray(), Contents(fixture.Root).Keys.ToArray());
		Assert.IsFalse(Directory.Exists(fixture.Absolute("_UPDATE_BACKUP")));
	}

	[TestMethod]
	public async Task APackageWithAnEntryThatLeavesTheProject_IsRefusedBeforeAnythingIsWritten()
	{
		(FixtureProject fixture, Project project, FakeSource source) = CreateProject(EngineIds.Ten);
		EngineUpdateService service = CreateService();

		_versions.Installed = new Version(1, 5, 0);

		EngineUpdateStatus status = await StatusAsync(service, project, source, _versions.Installed);

		_ = Zips.Write(source.Package.FilePath, "new", "Engine/Bin/x64/TombEngine.exe", "Engine/Bin/../../../escaped.txt");

		Dictionary<string, string> before = Contents(fixture.Root);
		EngineUpdateException exception = await Assert.ThrowsExceptionAsync<EngineUpdateException>(() => service.UpdateAsync(project, status, source));

		Assert.AreEqual(EngineUpdateProblem.PackageUnusable, exception.Problem);
		Assert.IsFalse(File.Exists(Path.Combine(Path.GetDirectoryName(fixture.Root) ?? string.Empty, "escaped.txt")));
		CollectionAssert.AreEquivalent(before.Keys.ToArray(), Contents(fixture.Root).Keys.ToArray());
		Assert.IsFalse(Directory.Exists(fixture.Absolute("_UPDATE_BACKUP")));
	}

	[TestMethod]
	public async Task ThePackageThatTheSourceCannotGive_IsPackageUnusable()
	{
		(_, Project project, FakeSource source) = CreateProject(EngineIds.Ten);
		EngineUpdateService service = CreateService();

		_versions.Installed = new Version(1, 5, 0);

		EngineUpdateStatus status = await StatusAsync(service, project, source, _versions.Installed);

		source.AcquireThrows = new PackageException(PackageProblem.HashMismatch, source.Package.FilePath, "The hash does not match.");

		EngineUpdateException exception = await Assert.ThrowsExceptionAsync<EngineUpdateException>(() => service.UpdateAsync(project, status, source));

		Assert.AreEqual(EngineUpdateProblem.PackageUnusable, exception.Problem);
	}

	[TestMethod]
	public async Task TheQuirkOfTheEngineRunsAfterTheFilesAreInPlace_AndItsFailureIsAWarning()
	{
		(_, Project project, FakeSource source) = CreateProject(EngineIds.Ten);
		EngineUpdateService service = CreateService();

		_versions.Installed = new Version(1, 5, 0);

		EngineUpdateStatus status = await StatusAsync(service, project, source, _versions.Installed);
		EngineUpdateResult result = await service.UpdateAsync(project, status, source);

		Assert.AreEqual(1, _quirks.AfterUpdateCalls);
		Assert.AreEqual(new Version(1, 7, 2), _quirks.LastNewVersion);
		Assert.AreEqual("new", File.ReadAllText(project.Root + "/Engine/Scripts/SystemStrings.lua"), "The files were in place when the quirk ran");
		Assert.AreEqual(0, result.Warnings.Count);

		_quirks.AfterUpdateThrows = new InvalidOperationException("The API description is missing.");

		EngineUpdateResult second = await service.UpdateAsync(project, status, source);

		CollectionAssert.AreEqual(new[] { "The API description is missing." }, second.Warnings.ToArray());
	}

	[TestMethod]
	public async Task TheTombEngineUpdateRegeneratesTheApiStubsOfTheNewVersion()
	{
		(FixtureProject fixture, Project project, FakeSource source) = CreateProject(EngineIds.Ten);
		EngineUpdateService service = CreateService(new EngineQuirkProvider());
		string api = Path.Combine(project.ScriptDirectory, TenApiStubs.ApiFolderName);

		_versions.Installed = new Version(1, 5, 0);

		EngineUpdateStatus status = await StatusAsync(service, project, source, _versions.Installed, new Version(1, 7, 2));

		// The legacy update wrote the language server configuration again whatever it held; a configuration that the author edited is kept now, and so is a file of the author in the
		// API folder.
		File.WriteAllText(Path.Combine(project.ScriptDirectory, TenApiStubs.LuarcFileName), "edited");
		_ = FixtureProjects.WriteText(Path.Combine(project.ScriptDirectory, TenApiStubs.ApiFolderName), "Mine.lua", "mine");

		EngineUpdateResult result = await service.UpdateAsync(project, status, source);

		Assert.AreEqual(1, result.Warnings.Count, string.Join("; ", result.Warnings));
		StringAssert.Contains(result.Warnings[0], TenApiStubs.LuarcFileName);
		Assert.AreEqual("edited", File.ReadAllText(Path.Combine(project.ScriptDirectory, TenApiStubs.LuarcFileName)));
		Assert.AreEqual("mine", File.ReadAllText(Path.Combine(api, "Mine.lua")), "A file of the author in the API folder is kept");
		Assert.IsTrue(File.Exists(Path.Combine(api, TenApiStubs.MainFileName)), "The stubs were generated");
		Assert.IsTrue(TenApiStubs.TryReadStamp(api, out Version? stamped));
		Assert.AreEqual(new Version(1, 7, 2), stamped);
		Assert.IsTrue(File.Exists(Path.Combine(project.ScriptDirectory, TenApiStubs.LuarcFileName)));
		Assert.IsNotNull(fixture);
	}

	[TestMethod]
	public void ARealProcessThatRunsFromTheProjectFolder_IsFoundByTheProbe()
	{
		string folder = _workspace.PathOf("probe");
		string copy = Path.Combine(folder, "FakeGame.exe");

		_ = Directory.CreateDirectory(folder);
		File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), copy);

		using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(copy, "/c ping -n 20 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })
			?? throw new AssertFailedException("The probe process did not start.");

		try
		{
			var probe = new GameProcessProbe();

			CollectionAssert.AreEqual(new[] { "FakeGame.exe" }, probe.FindRunning(folder).ToArray());
			Assert.AreEqual(0, probe.FindRunning(_workspace.PathOf("another")).Count);
		}
		finally
		{
			process.Kill(entireProcessTree: true);
			process.WaitForExit();
		}

		Assert.AreEqual(0, new GameProcessProbe().FindRunning(folder).Count, "Nothing runs from the folder any more");
	}

	private sealed class FakeVersions : IInstalledVersionSource
	{
		public Version Installed { get; set; } = new(1, 0);

		public Version ReadInstalled(Project project)
			=> Installed;
	}

	private sealed class FakeProbe : IGameProcessProbe
	{
		public string[] Running { get; set; } = [];

		public string? AskedAbout { get; private set; }

		public IReadOnlyList<string> FindRunning(string folder)
		{
			AskedAbout = folder;

			return Running;
		}
	}

	private sealed class FixedTime(DateTimeOffset now) : TimeProvider
	{
		public override DateTimeOffset GetUtcNow()
			=> now;

		public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
	}

	private sealed class RecordingQuirks : IEngineQuirkProvider, IEngineQuirks
	{
		public int AfterUpdateCalls { get; private set; }

		public Version? LastNewVersion { get; private set; }

		public Exception? AfterUpdateThrows { get; set; }

		public IEngineQuirks For(EngineDefinition engine)
			=> this;

		public Task AfterInstallAsync(InstallContext context, CancellationToken cancellationToken = default)
			=> Task.CompletedTask;

		public Task<IReadOnlyList<string>> CompleteOpenedProjectAsync(Project project, IdeResources resources, CancellationToken cancellationToken = default)
			=> Task.FromResult<IReadOnlyList<string>>([]);

		public Task<IReadOnlyList<string>> AfterUpdateAsync(UpdateContext context, CancellationToken cancellationToken = default)
		{
			AfterUpdateCalls++;
			LastNewVersion = context.NewVersion;

			return AfterUpdateThrows is null ? Task.FromResult<IReadOnlyList<string>>([]) : Task.FromException<IReadOnlyList<string>>(AfterUpdateThrows);
		}
	}

	private sealed class FakeSource : IEnginePackageSource
	{
		public FakeSource(EnginePackage package)
			=> Package = package;

		public EnginePackage Package { get; set; }

		public PackageException? ListThrows { get; set; }

		public PackageException? AcquireThrows { get; set; }

		public string Name => "Fake";

		public Task<IReadOnlyList<EnginePackage>> ListAsync(CancellationToken cancellationToken = default)
			=> ListThrows is null ? Task.FromResult<IReadOnlyList<EnginePackage>>([Package]) : Task.FromException<IReadOnlyList<EnginePackage>>(ListThrows);

		public Task<string> AcquireAsync(EnginePackage package, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
		{
			progress?.Report(0.5);
			progress?.Report(1.0);

			return AcquireThrows is null ? Task.FromResult(package.FilePath) : Task.FromException<string>(AcquireThrows);
		}
	}

	private sealed class FailingExtractor(IArchiveExtractor inner, int failOnCall, Exception? failure = null) : IArchiveExtractor
	{
		private int _calls;

		public Task<ArchiveExtractionResult> ExtractAsync(IEnumerable<System.IO.Compression.ZipArchiveEntry> entries, string targetDirectory, ArchiveExtractionOptions? options = null, IProgress<ArchiveExtractionProgress>? progress = null, CancellationToken cancellationToken = default)
			=> inner.ExtractAsync(entries, targetDirectory, options, progress, cancellationToken);

		public Task<ArchiveExtractionResult> ExtractArchivesAsync(IReadOnlyList<string> archivePaths, string targetDirectory, ArchiveExtractionOptions? options = null, IProgress<ArchiveExtractionProgress>? progress = null, CancellationToken cancellationToken = default)
			=> ++_calls == failOnCall ? Task.FromException<ArchiveExtractionResult>(failure ?? new IOException("The disk is full.")) : inner.ExtractArchivesAsync(archivePaths, targetDirectory, options, progress, cancellationToken);
	}
}
