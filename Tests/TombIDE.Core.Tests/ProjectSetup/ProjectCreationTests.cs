using Nickelony.Toolkit.ArchiveExtraction;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.NativeIcons;
using System.IO.Compression;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.Engines;
using TombIDE.Core.Extraction;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.ProjectSetup;

/// <summary>
/// Creating a project: the install steps of every engine, the music and audio steps, the optional FLEP component, the Tomb Engine fixups and API stubs, the
/// rollback, and the validation of the request. The install runs on packages made from the fixture projects, so no engine is shipped with the tests.
/// </summary>
[TestClass]
public class ProjectCreationTests
{
	private FixtureWorkspace _workspace = null!;
	private FakeInstallation _installation = null!;
	private ProjectCreator _creator = null!;

	public static IEnumerable<object[]> OfferedEngines
		=> EngineCatalog.BuiltIn.Engines.Where(static engine => engine.OfferedForNewProjects).Select(static engine => new object[] { engine.Id });

	[TestInitialize]
	public void CreateWorkspace()
	{
		_workspace = new FixtureWorkspace();
		_installation = FakeInstallation.Create(_workspace);
		_creator = new ProjectCreator(EngineCatalog.BuiltIn, new ToolkitArchiveExtractor(), new EngineQuirkProvider(), _installation.Resources);
	}

	[TestCleanup]
	public void DeleteWorkspace()
		=> _workspace.Dispose();

	private string PathIn(string relativePath)
		=> Path.GetFullPath(_workspace.PathOf(relativePath));

	private string NewRoot(string name = "My Project")
		=> PathIn("projects/" + name);

	private async Task<NewProjectRequest> RequestAsync(string engineId, string name = "My Project", params (string Entry, string Content)[] extraEntries)
	{
		(EnginePackage package, IEnginePackageSource source) = await _installation.PackageAsync(engineId, extraEntries);

		return new NewProjectRequest { Name = name, ProjectFolder = NewRoot(name), Engine = engineId, Package = package, PackageSource = source };
	}

	private static byte[] ReadAll(ZipArchiveEntry entry)
	{
		using Stream stream = entry.Open();
		using var buffer = new MemoryStream();

		stream.CopyTo(buffer);

		return buffer.ToArray();
	}

	private static async Task<ProjectSetupException> ExpectProblemAsync(Task<ProjectCreationResult> creation, ProjectSetupProblem problem)
	{
		ProjectSetupException exception = await Assert.ThrowsExceptionAsync<ProjectSetupException>(() => creation);

		Assert.AreEqual(problem, exception.Problem, exception.Message);

		return exception;
	}

	[TestMethod]
	[DynamicData(nameof(OfferedEngines))]
	public async Task ANewProjectOfEveryOfferedEngineIsCompleteAndOpens(string engineId)
	{
		NewProjectRequest request = await RequestAsync(engineId);

		ProjectCreationResult result = await _creator.CreateAsync(request);
		Project project = result.Project;

		Assert.AreEqual(engineId, project.Document.Engine);
		Assert.AreEqual("My Project", project.Name);
		Assert.AreEqual(NewRoot(), project.Root);
		Assert.AreEqual(Path.Combine(NewRoot(), "My Project.trproj"), project.FilePath);
		Assert.IsNull(project.FindProblem(), "The engine, the scripts and the folders are there");
		Assert.IsTrue(Directory.Exists(project.LevelsDirectory));
		Assert.IsTrue(File.Exists(Path.Combine(project.Root, "PLAY.exe")), "The launcher");
		Assert.IsTrue(File.Exists(Path.Combine(project.EngineRoot, "splash.xml")), "The splash settings go into the engine folder");
		Assert.IsFalse(File.Exists(Path.Combine(project.Root, PackageFiles.ManifestEntryName)), "The manifest of the package is not a file of the project");
		Assert.IsFalse(project.Structure.IsLegacy);

		// What was written is what reads back.
		ProjectFileContent reread = new ProjectFileReader(EngineCatalog.BuiltIn).Read(project.FilePath);

		Assert.AreEqual(ProjectFileFormat.Json, reread.Format);
		Assert.AreEqual(project.Document, reread.Document);
		Assert.AreEqual(0, reread.Document.Levels.Count);
	}

	[TestMethod]
	[DynamicData(nameof(OfferedEngines))]
	public async Task EveryLayerOfTheEngineIsExtractedIntoTheProject(string engineId)
	{
		NewProjectRequest request = await RequestAsync(engineId);
		EngineDefinition engine = EngineCatalog.BuiltIn.Get(engineId);

		ProjectCreationResult result = await _creator.CreateAsync(request);

		foreach (string layer in engine.Install.Layers)
			Assert.IsTrue(File.Exists(Path.Combine(result.Project.Root, FakeInstallation.LayerMarker(layer))), layer);
	}

	[TestMethod]
	[DynamicData(nameof(OfferedEngines))]
	public async Task TheLauncherCarriesTheIconOfTheEngine(string engineId)
	{
		NewProjectRequest request = await RequestAsync(engineId);
		ProjectCreationResult result = await _creator.CreateAsync(request);

		EngineDefinition engine = EngineCatalog.BuiltIn.Get(engineId);
		string launcher = Path.Combine(result.Project.Root, "PLAY.exe");
		string original = Path.Combine(_installation.Resources.TemplatesDirectory, "Shared", "PLAY.exe");
		IconImageSet expected = IcoCodec.Decode(File.ReadAllBytes(Path.Combine(_installation.Resources.TemplatesDirectory, engine.Install.LauncherIcon)));

		string[] Images(IconImageSet? icon)
			=> [.. (icon ?? throw new AssertFailedException("The launcher has no icon.")).Select(static image => image.Width + "x" + image.Height + ":" + Convert.ToHexString(image.Data.Span))];

		CollectionAssert.AreEqual(Images(expected), Images(ExecutableIconReader.Read(launcher)), "The icon of the engine is the icon of the launcher after the install");
		CollectionAssert.AreNotEqual(File.ReadAllBytes(original), File.ReadAllBytes(launcher), "The launcher that is bundled has no icon of its own.");
	}

	[TestMethod]
	public async Task ANewTombEngineProjectGetsItsFixups()
	{
		NewProjectRequest request = await RequestAsync(EngineIds.Ten);

		ProjectCreationResult result = await _creator.CreateAsync(request);
		string engineRoot = result.Project.EngineRoot;
		string scripts = result.Project.ScriptDirectory;

		Assert.IsTrue(Directory.GetDirectories(engineRoot).Any(static folder => Path.GetFileName(folder) == "Audio"), "The audio folder has a capital letter");
		Assert.IsFalse(Directory.GetDirectories(engineRoot).Any(static folder => Path.GetFileName(folder) == "audio"));
		Assert.IsTrue(File.Exists(Path.Combine(engineRoot, "Audio", "999.wav")), "005.wav is 999.wav");
		Assert.IsFalse(File.Exists(Path.Combine(engineRoot, "Audio", "005.wav")));
		Assert.IsTrue(File.Exists(Path.Combine(result.Project.Root, "Assets", "Wads", "TombEngine.wad2")), "The assets of the IDE are copied into the project");
		Assert.IsTrue(File.Exists(Path.Combine(scripts, ".API", "TEN.lua")), "The API stubs");
		Assert.IsTrue(File.Exists(Path.Combine(scripts, ".API", ".tide-api.json")));
		Assert.IsTrue(File.Exists(Path.Combine(scripts, ".luarc.json")));
		Assert.AreEqual(File.ReadAllText(Path.Combine(_installation.Resources.TenApiDirectory, ".luarc.json")), File.ReadAllText(Path.Combine(scripts, ".luarc.json")), "The configuration is the one of the IDE");

		// The stubs describe the version that was installed (the fixture executable says 1.7.2.0).
		StringAssert.Contains(File.ReadAllText(Path.Combine(scripts, ".API", ".tide-api.json")), "1.7.2");
	}

	[TestMethod]
	public async Task AnEngineThatHasNoQuirksGetsNoApiStubs()
	{
		NewProjectRequest request = await RequestAsync(EngineIds.Trle);

		ProjectCreationResult result = await _creator.CreateAsync(request);

		Assert.IsFalse(Directory.Exists(Path.Combine(result.Project.ScriptDirectory, ".API")));
		Assert.IsFalse(Directory.Exists(Path.Combine(result.Project.Root, "Assets")));
	}

	[TestMethod]
	public async Task TheLevelsFolderCanBeAnotherFolderThatTheProjectStoresAsAbsolute()
	{
		string levels = PathIn("elsewhere/My Levels");
		NewProjectRequest request = (await RequestAsync(EngineIds.Trle)) with { LevelsFolder = levels };

		ProjectCreationResult result = await _creator.CreateAsync(request);

		Assert.IsTrue(Directory.Exists(levels));
		Assert.AreEqual(levels, result.Project.LevelsDirectory);
		Assert.IsFalse(Directory.Exists(Path.Combine(result.Project.Root, "Levels")), "The default levels folder is not created when another one is chosen");
		Assert.AreEqual(levels.Replace('\\', '/'), result.Project.Document.LevelsFolder);
	}

	[TestMethod]
	public async Task ACustomScriptFolderReceivesTheScriptsOfThePackage()
	{
		string scripts = PathIn("elsewhere/My Scripts");
		NewProjectRequest request = (await RequestAsync(EngineIds.Trle)) with { ScriptFolder = scripts };

		ProjectCreationResult result = await _creator.CreateAsync(request);

		Assert.AreEqual(scripts, result.Project.ScriptDirectory);
		Assert.IsTrue(File.Exists(Path.Combine(scripts, "Script.txt")), "The package has its scripts in a Script folder; they go where the user chose");
		Assert.IsTrue(File.Exists(Path.Combine(scripts, "English.txt")));
		Assert.IsFalse(Directory.Exists(Path.Combine(result.Project.Root, "Script")), "The default folder is gone");
		Assert.IsNull(result.Project.FindProblem());
		Assert.AreEqual(scripts.Replace('\\', '/'), result.Project.Document.ScriptFolder);
	}

	[TestMethod]
	public async Task ACustomScriptFolderInsideTheProjectIsStoredRelative()
	{
		NewProjectRequest request = await RequestAsync(EngineIds.Trle);
		request = request with { ScriptFolder = Path.Combine(request.ProjectFolder, "My Scripts") };

		ProjectCreationResult result = await _creator.CreateAsync(request);

		Assert.AreEqual("My Scripts", result.Project.Document.ScriptFolder);
		Assert.IsTrue(File.Exists(Path.Combine(result.Project.Root, "My Scripts", "Script.txt")));
	}

	[TestMethod]
	public async Task TheDefaultScriptFolderOfAClassicEngineIsStoredAsFound()
	{
		NewProjectRequest request = await RequestAsync(EngineIds.Trng);

		ProjectCreationResult result = await _creator.CreateAsync(request);

		Assert.AreEqual("Script", result.Project.Document.ScriptFolder);

		ProjectCreationResult fixedFolder = await _creator.CreateAsync(await RequestAsync(EngineIds.Ten, "Fixed"));

		Assert.IsNull(fixedFolder.Project.Document.ScriptFolder, "An engine with a fixed script folder stores none");
	}

	[TestMethod]
	public async Task TheFlepComponentIsAddedOnlyWhenAskedFor()
	{
		NewProjectRequest without = await RequestAsync(EngineIds.Trng, "Without");
		NewProjectRequest with = (await RequestAsync(EngineIds.Trng, "With")) with { IncludeFlep = true };

		ProjectCreationResult withoutResult = await _creator.CreateAsync(without);
		ProjectCreationResult withResult = await _creator.CreateAsync(with);

		Assert.IsFalse(File.Exists(Path.Combine(withoutResult.Project.EngineRoot, "flep.exe")));
		Assert.IsFalse(Directory.Exists(Path.Combine(withoutResult.Project.Root, "Plugins", "Plugin_FlexiblePatcher")));
		Assert.IsTrue(File.Exists(Path.Combine(withResult.Project.EngineRoot, "flep.exe")));
		Assert.IsTrue(File.Exists(Path.Combine(withResult.Project.Root, "Plugins", "Plugin_FlexiblePatcher", "Plugin_FlexiblePatcher.dll")));
		Assert.AreEqual(Path.Combine(withResult.Project.Root, "Plugins"), withResult.Project.PluginsDirectory);
		Assert.IsNull(withResult.Project.Document.PluginsFolder, "The default plugins folder is not stored");
	}

	[TestMethod]
	public async Task ACustomPluginsFolderReceivesThePluginsOfTheFlepComponent()
	{
		string plugins = PathIn("elsewhere/My Plugins");
		NewProjectRequest request = (await RequestAsync(EngineIds.Trng)) with { PluginsFolder = plugins, IncludeFlep = true };

		ProjectCreationResult result = await _creator.CreateAsync(request);

		Assert.AreEqual(plugins, result.Project.PluginsDirectory);
		Assert.IsTrue(File.Exists(Path.Combine(plugins, "Plugin_FlexiblePatcher", "Plugin_FlexiblePatcher.dll")));
		Assert.IsFalse(Directory.Exists(Path.Combine(result.Project.Root, "Plugins")));
		Assert.AreEqual(plugins.Replace('\\', '/'), result.Project.Document.PluginsFolder);
	}

	[TestMethod]
	public async Task AMusicPackIsExtractedIntoTheEngineFolderAndWithoutOneTheMusicFolderIsEmpty()
	{
		string music = Zips.Write(PathIn("music.zip"), "track", "music/01.mp3", "music/02.mp3");
		NewProjectRequest with = (await RequestAsync(EngineIds.Tr1x, "With")) with { MusicPackArchive = music };
		NewProjectRequest without = await RequestAsync(EngineIds.Tr1x, "Without");

		ProjectCreationResult withResult = await _creator.CreateAsync(with);
		ProjectCreationResult withoutResult = await _creator.CreateAsync(without);

		Assert.IsTrue(File.Exists(Path.Combine(withResult.Project.EngineRoot, "music", "01.mp3")));
		Assert.IsTrue(Directory.Exists(Path.Combine(withoutResult.Project.EngineRoot, "music")));
		Assert.AreEqual(0, Directory.GetFileSystemEntries(Path.Combine(withoutResult.Project.EngineRoot, "music")).Length);
	}

	[TestMethod]
	public async Task AMusicPackThatIsNotAZipFileIsRefusedBeforeAnythingIsWritten()
	{
		string notZip = PathIn("music.zip");
		File.WriteAllText(notZip, "not a zip");
		NewProjectRequest request = (await RequestAsync(EngineIds.Tr2x)) with { MusicPackArchive = notZip };

		ProjectSetupException exception = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.MusicPackInvalid);

		Assert.AreEqual(notZip, exception.Detail);
		Assert.IsFalse(Directory.Exists(request.ProjectFolder));
	}

	[TestMethod]
	public async Task AMusicPackIsIgnoredByAnEngineThatHasNone()
	{
		NewProjectRequest request = (await RequestAsync(EngineIds.Trle)) with { MusicPackArchive = PathIn("not-there.zip") };

		ProjectCreationResult result = await _creator.CreateAsync(request);

		Assert.IsNull(result.Project.FindProblem());
	}

	[TestMethod]
	public async Task TheOriginalAudioOfTheGameIsCopiedIntoTheAudioFolder()
	{
		string audio = PathIn("original/audio");
		FixtureProjects.WriteText(audio, "CDAUDIO.WAD", "original");
		FixtureProjects.WriteText(audio, "other.wad", "other");
		NewProjectRequest request = (await RequestAsync(EngineIds.Tr3x)) with { OriginalAudioFolder = audio };

		ProjectCreationResult result = await _creator.CreateAsync(request);

		Assert.AreEqual("original", File.ReadAllText(Path.Combine(result.Project.EngineRoot, "audio", "CDAUDIO.WAD")));
		Assert.IsFalse(File.Exists(Path.Combine(result.Project.EngineRoot, "audio", "other.wad")), "Only the files that the engine names are copied");
	}

	[TestMethod]
	public async Task WithoutTheOriginalAudioTheAudioFolderIsStillThere()
	{
		NewProjectRequest request = await RequestAsync(EngineIds.Tr3x);

		ProjectCreationResult result = await _creator.CreateAsync(request);

		Assert.IsTrue(Directory.Exists(Path.Combine(result.Project.EngineRoot, "audio")));
	}

	[TestMethod]
	public async Task AnAudioFolderThatLacksAFileIsRefusedBeforeAnythingIsWritten()
	{
		string audio = PathIn("original/audio");
		FixtureProjects.WriteText(audio, "other.wad", "other");
		NewProjectRequest request = (await RequestAsync(EngineIds.Tr3x)) with { OriginalAudioFolder = audio };

		ProjectSetupException exception = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.OriginalAudioIncomplete);

		Assert.AreEqual("cdaudio.wad", exception.Detail);
		Assert.IsFalse(Directory.Exists(request.ProjectFolder));
	}

	[TestMethod]
	public async Task AProjectNameThatIsNotAFileNameIsKeptAndTheProjectFileIsSanitized()
	{
		NewProjectRequest request = (await RequestAsync(EngineIds.Trle, "Raid: the <Tomb>")) with { ProjectFolder = NewRoot("Raid_ the _Tomb_") };

		ProjectCreationResult result = await _creator.CreateAsync(request);

		Assert.AreEqual("Raid: the <Tomb>", result.Project.Name);
		Assert.AreEqual(Path.Combine(NewRoot("Raid_ the _Tomb_"), "Raid_ the _Tomb_.trproj"), result.Project.FilePath);
		Assert.IsTrue(File.Exists(result.Project.FilePath));
	}

	[TestMethod]
	public async Task AProjectFolderThatExistsAndIsEmptyIsUsed()
	{
		NewProjectRequest request = await RequestAsync(EngineIds.Trle);
		_ = Directory.CreateDirectory(request.ProjectFolder);

		ProjectCreationResult result = await _creator.CreateAsync(request);

		Assert.IsNull(result.Project.FindProblem());
	}

	[TestMethod]
	public async Task ProgressGoesThroughTheStepsAndEndsComplete()
	{
		NewProjectRequest request = await RequestAsync(EngineIds.Ten);
		var reports = new List<ProjectCreationProgress>();

		_ = await _creator.CreateAsync(request, new ImmediateProgress<ProjectCreationProgress>(reports.Add));

		Assert.AreEqual(ProjectCreationStep.Preparing, reports[0].Step);
		Assert.AreEqual(new ProjectCreationProgress(ProjectCreationStep.Saving, 1.0), reports[^1]);

		foreach (ProjectCreationStep step in new[] { ProjectCreationStep.Extracting, ProjectCreationStep.Finishing, ProjectCreationStep.AddingLauncher, ProjectCreationStep.Saving })
			Assert.IsTrue(reports.Any(report => report.Step == step), step.ToString());
	}

	[TestMethod]
	[DataRow("")]
	[DataRow("   ")]
	public async Task AnEmptyNameIsRefused(string name)
	{
		NewProjectRequest request = (await RequestAsync(EngineIds.Trle)) with { Name = name };

		_ = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.InvalidName);
	}

	[TestMethod]
	[DataRow("Engine")]
	[DataRow("engine")]
	[DataRow("  ENGINE ")]
	[DataRow("Engine. ")]
	public async Task TheNameEngineIsRefusedInAnyCase(string name)
	{
		NewProjectRequest request = (await RequestAsync(EngineIds.Trle)) with { Name = name };

		_ = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.ReservedName);
	}

	[TestMethod]
	public async Task AProjectFolderCalledEngineIsRefused()
	{
		NewProjectRequest request = (await RequestAsync(EngineIds.Trle)) with { ProjectFolder = NewRoot("engine") };

		_ = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.ReservedName);
	}

	[TestMethod]
	public async Task AProjectFolderThatHasFilesIsRefusedAndLeftAlone()
	{
		NewProjectRequest request = await RequestAsync(EngineIds.Trle);
		_ = FixtureProjects.WriteText(request.ProjectFolder, "mine.txt", "mine");

		ProjectSetupException exception = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.FolderNotEmpty);

		Assert.AreEqual(request.ProjectFolder, exception.Detail);
		CollectionAssert.AreEqual(new[] { "mine.txt" }, Directory.GetFileSystemEntries(request.ProjectFolder).Select(Path.GetFileName).ToArray());
	}

	[TestMethod]
	public async Task AnEmptyProjectFolderThatGetsFilesWhileThePackageIsAcquiredIsRefusedAndLeftAlone()
	{
		NewProjectRequest request = await RequestAsync(EngineIds.Trle);
		_ = Directory.CreateDirectory(request.ProjectFolder);

		// Something writes into the folder after the check and before the folders are prepared (a download can take minutes).
		request = request with { PackageSource = new WritingWhileAcquiring(request.PackageSource, request.ProjectFolder) };

		_ = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.FolderNotEmpty);

		CollectionAssert.AreEqual(new[] { "theirs.txt" }, Directory.GetFileSystemEntries(request.ProjectFolder).Select(Path.GetFileName).ToArray(), "The undo does not empty a folder that has files of someone else.");
	}

	private sealed class WritingWhileAcquiring(IEnginePackageSource inner, string folder) : IEnginePackageSource
	{
		public string Name => inner.Name;

		public Task<IReadOnlyList<EnginePackage>> ListAsync(CancellationToken cancellationToken = default)
			=> inner.ListAsync(cancellationToken);

		public Task<string> AcquireAsync(EnginePackage package, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
		{
			File.WriteAllText(Path.Combine(folder, "theirs.txt"), "theirs");

			return inner.AcquireAsync(package, progress, cancellationToken);
		}
	}

	[TestMethod]
	[DataRow("levels")]
	[DataRow("scripts")]
	[DataRow("plugins")]
	public async Task AFolderOutsideTheProjectThatHasFilesIsRefused(string which)
	{
		string folder = PathIn("elsewhere/" + which);
		_ = FixtureProjects.WriteText(folder, "mine.txt", "mine");
		NewProjectRequest request = (await RequestAsync(EngineIds.Trng)) with { };

		request = which switch
		{
			"levels" => request with { LevelsFolder = folder },
			"scripts" => request with { ScriptFolder = folder },
			_ => request with { PluginsFolder = folder }
		};

		ProjectSetupException exception = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.FolderNotEmpty);

		Assert.AreEqual(folder, exception.Detail);
		Assert.IsFalse(Directory.Exists(request.ProjectFolder), "Nothing was created");
	}

	[TestMethod]
	public async Task TheThreeFoldersMustBeDifferent()
	{
		string folder = PathIn("elsewhere/same");
		NewProjectRequest request = (await RequestAsync(EngineIds.Trng)) with { LevelsFolder = folder, ScriptFolder = folder };

		_ = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.FoldersOverlap);
	}

	[TestMethod]
	public async Task TheLevelsFolderCannotHoldTheProjectFolder()
	{
		NewProjectRequest request = await RequestAsync(EngineIds.Trle);
		request = request with { LevelsFolder = Path.GetDirectoryName(request.ProjectFolder) };

		_ = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.FoldersOverlap);
		Assert.IsFalse(Directory.Exists(request.ProjectFolder), "Nothing was created");
	}

	[TestMethod]
	public async Task AFolderCannotBeTheProjectFolderItself()
	{
		NewProjectRequest request = await RequestAsync(EngineIds.Trle);
		request = request with { LevelsFolder = request.ProjectFolder };

		_ = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.FoldersOverlap);
	}

	[TestMethod]
	[DataRow(EngineIds.Ten)]
	[DataRow(EngineIds.Tr1x)]
	[DataRow(EngineIds.Tr2x)]
	[DataRow(EngineIds.Tr3x)]
	public async Task AnEngineWithAFixedScriptFolderRefusesAnotherOne(string engineId)
	{
		NewProjectRequest request = (await RequestAsync(engineId)) with { ScriptFolder = PathIn("elsewhere/scripts") };

		_ = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.ScriptFolderNotChangeable);
	}

	[TestMethod]
	public async Task OnlyAnEngineWithPluginsTakesAPluginsFolder()
	{
		NewProjectRequest request = (await RequestAsync(EngineIds.Trle)) with { PluginsFolder = PathIn("elsewhere/plugins") };

		_ = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.PluginsNotSupported);
	}

	[TestMethod]
	public async Task OnlyAnEngineWithAFlepComponentTakesIt()
	{
		NewProjectRequest request = (await RequestAsync(EngineIds.Trle)) with { IncludeFlep = true };

		_ = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.FlepNotAvailable);
	}

	[TestMethod]
	[DataRow(EngineIds.Tr2Main)]
	[DataRow(EngineIds.Tomb3)]
	public async Task AnEngineThatIsNoLongerOfferedCreatesNoNewProjects(string engineId)
	{
		(EnginePackage package, IEnginePackageSource source) = await _installation.PackageAsync(engineId);
		var request = new NewProjectRequest { Name = "Old", ProjectFolder = NewRoot("Old"), Engine = engineId, Package = package, PackageSource = source };

		_ = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.EngineNotOffered);
		Assert.IsFalse(Directory.Exists(request.ProjectFolder));
	}

	[TestMethod]
	public async Task AnEngineThatIsNotKnownIsRefused()
	{
		NewProjectRequest request = (await RequestAsync(EngineIds.Trle)) with { Engine = "future-engine" };

		_ = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.EngineUnknown);
	}

	[TestMethod]
	public async Task APackageOfAnotherEngineIsRefused()
	{
		NewProjectRequest request = (await RequestAsync(EngineIds.Trle)) with { Engine = EngineIds.Ten };

		_ = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.PackageEngineMismatch);
	}

	[TestMethod]
	public async Task AMissingLayerArchiveIsFoundBeforeAnythingIsWritten()
	{
		NewProjectRequest request = await RequestAsync(EngineIds.Ten);

		File.Delete(Path.Combine(_installation.Resources.TemplatesDirectory, "Sounds", "TEN.zip"));

		ProjectSetupException exception = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.ArchiveMissing);

		StringAssert.EndsWith(exception.Detail, "TEN.zip");
		Assert.IsFalse(Directory.Exists(request.ProjectFolder));
	}

	[TestMethod]
	public async Task AMissingAssetsFolderIsReportedByNameBeforeAnythingIsWritten()
	{
		// An installation that lacks the Assets folder is incomplete: a new Tomb Engine project starts with a copy of it. The folder is named, and the other engines do not need it.
		NewProjectRequest request = await RequestAsync(EngineIds.Ten);

		Directory.Delete(_installation.Resources.AssetsDirectory, recursive: true);

		ProjectSetupException exception = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.AssetsMissing);

		Assert.AreEqual(_installation.Resources.AssetsDirectory, exception.Detail);
		Assert.IsFalse(Directory.Exists(request.ProjectFolder));

		NewProjectRequest classic = await RequestAsync(EngineIds.Trle);

		_ = await _creator.CreateAsync(classic);
	}

	[TestMethod]
	public async Task APackageThatChangesAfterItWasOfferedIsRefusedByItsHash()
	{
		// A source with a hash (the index of the bundled folder) refuses a file that no longer matches it.
		string presets = PathIn("ide/Templates/Presets");
		string package = _installation.BuildPackage(EngineIds.Trle);
		string hash = await PackageVerifier.ComputeSha256Async(package);

		_ = Directory.CreateDirectory(presets);
		File.Copy(package, Path.Combine(presets, "TR4.zip"));
		File.WriteAllText(Path.Combine(presets, PackageFiles.IndexFileName), "{ \"formatVersion\": 1, \"packages\": [ { \"id\": \"trle\", \"file\": \"TR4.zip\", \"sha256\": \"" + hash + "\" } ] }");

		var source = new BundledPackageSource(EngineCatalog.BuiltIn, presets);
		EnginePackage offered = (await source.ListAsync()).Single();

		File.AppendAllText(Path.Combine(presets, "TR4.zip"), "tampered");

		var request = new NewProjectRequest { Name = "P", ProjectFolder = NewRoot("P"), Engine = EngineIds.Trle, Package = offered, PackageSource = source };

		PackageException exception = await Assert.ThrowsExceptionAsync<PackageException>(() => _creator.CreateAsync(request));

		Assert.AreEqual(PackageProblem.HashMismatch, exception.Problem);
		Assert.IsFalse(Directory.Exists(request.ProjectFolder));
	}

	[TestMethod]
	public async Task APackageThatLeavesTheProjectIncompleteIsRolledBack()
	{
		// A package of a classic engine without its scripts: the project cannot open, so it is not kept.
		string package = _installation.BuildPackage(EngineIds.Trle);
		string broken = PathIn("broken.zip");

		using (var source = ZipFile.OpenRead(package))
		{
			_ = Zips.WriteBytes(broken, [.. source.Entries.Where(static entry => !entry.FullName.StartsWith("Script/", StringComparison.Ordinal) && !entry.FullName.EndsWith('/')).Select(static entry => (entry.FullName, ReadAll(entry)))]);
		}

		var fileSource = new FilePackageSource(EngineCatalog.BuiltIn, broken);
		EnginePackage offered = (await fileSource.ListAsync()).Single();
		string elsewhere = PathIn("elsewhere/levels");
		var request = new NewProjectRequest { Name = "P", ProjectFolder = NewRoot("P"), Engine = EngineIds.Trle, Package = offered, PackageSource = fileSource, LevelsFolder = elsewhere };

		ProjectSetupException exception = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.PackageIncomplete);

		Assert.IsNotNull(exception.Detail);
		Assert.IsFalse(Directory.Exists(request.ProjectFolder), "The project folder that the install created is removed");
		Assert.IsFalse(Directory.Exists(elsewhere), "So is the levels folder that it created elsewhere");
	}

	[TestMethod]
	public async Task AFolderThatWasThereAndEmptyIsEmptyAgainAfterAFailure()
	{
		string package = _installation.BuildPackage(EngineIds.Trle, ("Engine/../../escape.txt", "evil"));
		var source = new FilePackageSource(EngineCatalog.BuiltIn, package);
		EnginePackage offered = (await source.ListAsync()).Single();
		string root = NewRoot("P");

		_ = Directory.CreateDirectory(root);

		var request = new NewProjectRequest { Name = "P", ProjectFolder = root, Engine = EngineIds.Trle, Package = offered, PackageSource = source };

		ProjectSetupException exception = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.InstallFailed);

		Assert.IsInstanceOfType(exception.InnerException, typeof(InvalidDataException));
		Assert.IsTrue(Directory.Exists(root));
		Assert.AreEqual(0, Directory.GetFileSystemEntries(root).Length);
		Assert.IsFalse(File.Exists(PathIn("projects/escape.txt")), "The entry that climbs out of the project folder is not written");
	}

	[TestMethod]
	public async Task AFileThatAnAntivirusBlockedIsReportedAsBlockedAndTheFolderIsEmptyAgain()
	{
		NewProjectRequest request = await RequestAsync(EngineIds.Ten);
		var blocking = new ProjectCreator(EngineCatalog.BuiltIn, new BlockedExtractor(), new EngineQuirkProvider(), _installation.Resources);

		ProjectSetupException exception = await ExpectProblemAsync(blocking.CreateAsync(request), ProjectSetupProblem.FileBlocked);

		Assert.AreEqual(Path.GetFullPath(request.ProjectFolder), Path.GetFullPath(exception.Detail!), "The detail is the project folder, which the message asks the user to allow.");
		Assert.IsFalse(Directory.Exists(request.ProjectFolder), "What the install created is removed");
	}

	[TestMethod]
	public async Task AParentFolderThatDeniesAccessIsReportedAsNotWritableBeforeAnythingIsExtracted()
	{
		NewProjectRequest request = await RequestAsync(EngineIds.Ten);
		string parent = Path.GetDirectoryName(Path.GetFullPath(request.ProjectFolder))!;

		_ = Directory.CreateDirectory(parent);

		// An explicit deny of creating folders and files, for the user that runs the test.
		var identity = System.Security.Principal.WindowsIdentity.GetCurrent().User!;
		var rule = new System.Security.AccessControl.FileSystemAccessRule(identity, System.Security.AccessControl.FileSystemRights.CreateDirectories | System.Security.AccessControl.FileSystemRights.CreateFiles, System.Security.AccessControl.AccessControlType.Deny);
		var directory = new DirectoryInfo(parent);
		System.Security.AccessControl.DirectorySecurity security = directory.GetAccessControl();

		security.AddAccessRule(rule);
		directory.SetAccessControl(security);

		try
		{
			ProjectSetupException exception = await ExpectProblemAsync(_creator.CreateAsync(request), ProjectSetupProblem.FolderNotWritable);

			Assert.AreEqual(Path.GetFullPath(request.ProjectFolder), Path.GetFullPath(exception.Detail!), "The detail is the folder that cannot be written to.");
			Assert.IsFalse(Directory.Exists(request.ProjectFolder));
		}
		finally
		{
			security = directory.GetAccessControl();
			_ = security.RemoveAccessRule(rule);
			directory.SetAccessControl(security);
		}
	}

	// An extractor whose first file is taken away by a virus scanner.
	private sealed class BlockedExtractor : IArchiveExtractor
	{
		public Task<ArchiveExtractionResult> ExtractAsync(IEnumerable<ZipArchiveEntry> entries, string targetDirectory, ArchiveExtractionOptions? options = null, IProgress<ArchiveExtractionProgress>? progress = null, CancellationToken cancellationToken = default)
			=> throw new IOException("Operation did not complete successfully because the file contains a virus or potentially unwanted software.", unchecked((int)0x800700E1));

		public Task<ArchiveExtractionResult> ExtractArchivesAsync(IReadOnlyList<string> archivePaths, string targetDirectory, ArchiveExtractionOptions? options = null, IProgress<ArchiveExtractionProgress>? progress = null, CancellationToken cancellationToken = default)
			=> throw new IOException("Operation did not complete successfully because the file contains a virus or potentially unwanted software.", unchecked((int)0x800700E1));
	}

	[TestMethod]
	public async Task ACanceledInstallIsUndone()
	{
		NewProjectRequest request = await RequestAsync(EngineIds.Ten);
		using var cancellation = new CancellationTokenSource();
		var progress = new ImmediateProgress<ProjectCreationProgress>(report =>
		{
			if (report.Step == ProjectCreationStep.Extracting)
				cancellation.Cancel();
		});

		await Cancellation.ExpectAsync(() => _creator.CreateAsync(request, progress, cancellation.Token));

		Assert.IsFalse(Directory.Exists(request.ProjectFolder));
	}

	[TestMethod]
	public async Task ACanceledTokenCreatesNothing()
	{
		NewProjectRequest request = await RequestAsync(EngineIds.Trle);
		using var cancellation = new CancellationTokenSource();

		cancellation.Cancel();

		await Cancellation.ExpectAsync(() => _creator.CreateAsync(request, cancellationToken: cancellation.Token));

		Assert.IsFalse(Directory.Exists(request.ProjectFolder));
	}

	[TestMethod]
	[DataRow(EngineIds.Ten, true)]
	[DataRow(EngineIds.Trng, true)]
	[DataRow(EngineIds.Trle, false)]
	[DataRow(EngineIds.Tr1x, false)]
	public async Task TheShippedPackagesInstallAProjectThatOpens(string engineId, bool includeFlep)
	{
		// The one install that runs on the packages, layers, launcher and assets that ship with the IDE: it shows that the install data of the catalog is right for them.
		var resources = new IdeResources(RepositoryResources.TemplatesDirectory, RepositoryResources.AssetsDirectory, RepositoryResources.TenApiDirectory);
		var creator = new ProjectCreator(EngineCatalog.BuiltIn, new ToolkitArchiveExtractor(), new EngineQuirkProvider(), resources);
		var source = new BundledPackageSource(EngineCatalog.BuiltIn, resources.PresetsDirectory);
		EnginePackage package = (await source.ListAsync()).Single(candidate => candidate.Engine == engineId);
		var request = new NewProjectRequest { Name = "Shipped", ProjectFolder = NewRoot("Shipped"), Engine = engineId, Package = package, PackageSource = source, IncludeFlep = includeFlep && engineId == EngineIds.Trng };

		ProjectCreationResult result;

		try
		{
			result = await creator.CreateAsync(request);
		}
		catch (ProjectSetupException exception) when (exception.Problem == ProjectSetupProblem.FileBlocked && FindVirusVerdict(exception) is { } verdict)
		{
			// A virus scanner of the machine (Microsoft Defender flags the tomb4.exe of TRNG) refused a shipped file: the run says nothing about the install data of the catalog.
			Assert.Inconclusive($"A virus scanner of this machine refused a shipped file of the {engineId} package, so the install could not be checked here: {verdict.Message}");
			return;
		}

		Assert.IsNull(result.Project.FindProblem());
		Assert.IsNotNull(result.Project.FindEngineExecutable());
		Assert.IsNotNull(result.Project.FindDefaultLanguageFile());
		Assert.AreNotEqual(InstalledVersionReader.Unknown, result.Project.ReadInstalledVersion());
		Assert.IsTrue(File.Exists(Path.Combine(result.Project.Root, "PLAY.exe")));

		if (includeFlep && engineId == EngineIds.Trng)
			Assert.IsTrue(File.Exists(Path.Combine(result.Project.EngineRoot, "flep.exe")));

		if (engineId == EngineIds.Ten)
		{
			Assert.IsTrue(File.Exists(Path.Combine(result.Project.ScriptDirectory, ".API", "TEN.lua")));
			Assert.IsTrue(File.Exists(Path.Combine(result.Project.Root, "Assets", "Wads", "TombEngine.wad2")));
			Assert.IsTrue(File.Exists(Path.Combine(result.Project.EngineRoot, "Audio", "999.wav")));
		}
	}

	/// <summary>
	/// Finds the error of the system that says a virus scanner found or removed a file (ERROR_VIRUS_INFECTED or ERROR_VIRUS_DELETED, as the HResult of an <see cref="IOException"/>), in an
	/// exception or its inner exceptions.
	/// </summary>
	private static IOException? FindVirusVerdict(Exception exception)
	{
		const int VirusInfected = unchecked((int)0x800700E1);
		const int VirusDeleted = unchecked((int)0x800700E2);

		for (Exception? candidate = exception; candidate is not null; candidate = candidate.InnerException)
		{
			if (candidate is IOException { HResult: VirusInfected or VirusDeleted } verdict)
				return verdict;
		}

		return null;
	}
}
