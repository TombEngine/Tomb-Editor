using Nickelony.Toolkit.ArchiveExtraction;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.IO.Compression;
using TombIDE.Core.Engines;
using TombIDE.Core.Extraction;
using TombIDE.Core.LevelManager;
using TombIDE.Core.PluginManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using TombIDE.Presentation.PluginManager;
using TombLib.Scripting.Building;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.PluginManager;

/// <summary>
/// The plugin services on a generated project of an engine with plugins and generated plugins: the list with the display names, installing from a zip file or a folder
/// (the extraction is confined), deploying to the engine folder and to the folder of the plugin mnemonics, removing through the recycle bin, and taking the plugins of an older install.
/// The recycle bin is a recorder; the mnemonics folder is a folder of the test.
/// </summary>
[TestClass]
public class PluginServiceTests
{
	private static readonly byte[] s_png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];

	private FixtureWorkspace _workspace = null!;
	private FixtureProject _fixture = null!;
	private Project _project = null!;
	private RecordingRecycler _recycler = null!;
	private PluginServiceOptions _options = null!;
	private PluginService _service = null!;

	private string PluginsFolder => _fixture.Absolute("Plugins");

	private string EngineFolder => _fixture.Absolute("Engine");

	private string Mnemonics => _workspace.PathOf("ide/NGC");

	private string Bundled => _workspace.PathOf("ide/TRNG Plugins");

	[TestInitialize]
	public void CreateProject()
	{
		_workspace = new FixtureWorkspace();
		_fixture = _workspace.CreateProject(EngineIds.Trng);
		_project = Documents.ProjectOf(_fixture);
		_recycler = new RecordingRecycler();
		_options = new PluginServiceOptions(Mnemonics, Bundled);
		_service = new PluginService(new ToolkitArchiveExtractor(), _recycler, _options);

		_ = Directory.CreateDirectory(Mnemonics);
	}

	[TestCleanup]
	public void DeleteWorkspace()
		=> _workspace.Dispose();

	private string WritePlugin(string name, string? displayName = null, string? description = null, bool script = false, string dllText = "dll v1", string? markdown = null)
	{
		string folder = Path.Combine(PluginsFolder, name);

		_ = FixtureProjects.WriteText(folder, name + ".dll", dllText);

		if (displayName is not null)
			_ = FixtureProjects.WriteText(folder, name + ".btn", "SOMETHING#else\r\nNAME#" + displayName + "\r\nOTHER#x");

		if (description is not null)
			_ = FixtureProjects.WriteText(folder, name + ".txt", description);

		if (markdown is not null)
			_ = FixtureProjects.WriteText(folder, name + ".md", markdown);

		if (script)
			_ = FixtureProjects.WriteText(folder, name + ".script", "script of " + name);

		return folder;
	}

	private string MakeZip(string name, params (string Name, string Content)[] entries)
		=> Zips.Write(_workspace.PathOf("zips/" + name + ".zip"), entries);

	[TestMethod]
	public async Task ThePluginsAreListedByTheirDisplayNames_WithTheDllNameForThoseWithoutOne()
	{
		_ = WritePlugin("plugin_zebra", "Zebra Crossing");
		_ = WritePlugin("plugin_lanterns", "Lantern Light Effects", "A **lantern** effect.");
		_ = WritePlugin("plugin_plain");
		_ = FixtureProjects.WriteText(PluginsFolder, "not a plugin/readme.txt");

		IReadOnlyList<PluginInfo> plugins = await _service.ListAsync(_project);

		CollectionAssert.AreEqual(new[] { "Lantern Light Effects", "plugin_plain.dll", "Zebra Crossing" }, plugins.Select(static plugin => plugin.Name).ToArray(), "Alphabetical, and the DLL file name when there is no display name");
		Assert.AreEqual("plugin_lanterns.dll", plugins[0].DllFileName);
		Assert.AreEqual("plugin_lanterns", plugins[0].ScriptName);
		Assert.AreEqual("A **lantern** effect.", plugins[0].Description);
		Assert.AreEqual(PluginDescriptionFormat.PlainText, plugins[0].DescriptionFormat, "A .txt file is plain text, whatever marks of Markdown it has.");
		Assert.IsNull(plugins[1].DisplayName);
		Assert.IsNull(plugins[1].Description);
		Assert.AreEqual(Path.Combine(PluginsFolder, "plugin_lanterns"), plugins[0].FolderPath);
	}

	[TestMethod]
	public async Task AMarkdownFileIsAMarkdownDescription_AndATextFileIsPlainText_WhateverTheTextSays()
	{
		_ = WritePlugin("plugin_notes", markdown: "# Notes\r\n\r\nPlain words, no marks.");
		_ = WritePlugin("plugin_marks", description: "# Not a heading\r\n- not a list\r\n**not bold**");

		IReadOnlyList<PluginInfo> plugins = await _service.ListAsync(_project);
		PluginInfo notes = plugins.Single(static plugin => plugin.ScriptName == "plugin_notes");
		PluginInfo marks = plugins.Single(static plugin => plugin.ScriptName == "plugin_marks");

		Assert.AreEqual(PluginDescriptionFormat.Markdown, notes.DescriptionFormat);
		Assert.AreEqual("# Notes\r\n\r\nPlain words, no marks.", notes.Description);
		Assert.AreEqual(PluginDescriptionFormat.PlainText, marks.DescriptionFormat);
		Assert.AreEqual("# Not a heading\r\n- not a list\r\n**not bold**", marks.Description);
	}

	[TestMethod]
	public async Task AMarkdownFileWinsOverATextFileOfTheSamePlugin()
	{
		_ = WritePlugin("plugin_both", description: "the text", markdown: "the **markdown**");

		PluginInfo plugin = (await _service.ListAsync(_project)).Single();

		Assert.AreEqual("the **markdown**", plugin.Description);
		Assert.AreEqual(PluginDescriptionFormat.Markdown, plugin.DescriptionFormat);
	}

	[TestMethod]
	public async Task AMarkdownFileWithNoTextDoesNotHideTheTextFile()
	{
		_ = WritePlugin("plugin_blank", description: "the text", markdown: "  \r\n");

		PluginInfo plugin = (await _service.ListAsync(_project)).Single();

		Assert.AreEqual("the text", plugin.Description);
		Assert.AreEqual(PluginDescriptionFormat.PlainText, plugin.DescriptionFormat);
	}

	[TestMethod]
	public async Task APlainTextDescriptionKeepsItsSpacesAndLineBreaksExactly()
	{
		const string Text = "  Indented line\r\n\r\n\tTabbed    spaced\r\nlast line  \r\n";

		_ = WritePlugin("plugin_spaced", description: Text);

		Assert.AreEqual(Text, (await _service.ListAsync(_project)).Single().Description);
	}

	[TestMethod]
	public async Task APluginThatShipsNoDescriptionHasNone()
	{
		_ = WritePlugin("plugin_quiet");

		PluginInfo plugin = (await _service.ListAsync(_project)).Single();

		Assert.IsNull(plugin.Description);
	}

	[TestMethod]
	public async Task AnEmptyNameLineIsNoDisplayName()
	{
		string folder = WritePlugin("plugin_blank");

		_ = FixtureProjects.WriteText(folder, "plugin_blank.btn", "NAME#   \r\n");

		PluginInfo plugin = (await _service.ListAsync(_project)).Single();

		Assert.IsNull(plugin.DisplayName);
		Assert.AreEqual("plugin_blank.dll", plugin.Name);
	}

	[TestMethod]
	public async Task TheLogoIsTheFirstFileThatIsReallyAnImage()
	{
		string folder = WritePlugin("plugin_logo");

		_ = FixtureProjects.WriteText(folder, "a.png", "this is not a png");
		File.WriteAllBytes(Path.Combine(folder, "b.png"), s_png);
		File.WriteAllBytes(Path.Combine(folder, "c.jpg"), [0xFF, 0xD8, 0xFF, 0xE0]);

		PluginInfo plugin = (await _service.ListAsync(_project)).Single();

		Assert.AreEqual(Path.Combine(folder, "b.png"), plugin.LogoPath);
		Assert.IsNull((await _service.ListAsync(_project)).Single(p => p == plugin).DisplayName);

		WritePlugin("plugin_nologo");

		Assert.IsNull((await _service.ListAsync(_project)).Single(p => p.ScriptName == "plugin_nologo").LogoPath);
	}

	[TestMethod]
	public async Task APluginIsDeployedWhenTheEngineFolderHasThisVersionOfItsLibrary()
	{
		string folder = WritePlugin("plugin_one");

		Assert.IsFalse((await _service.ListAsync(_project)).Single().IsDeployed, "Not there");

		_ = await _service.DeployAsync(_project);

		Assert.IsTrue((await _service.ListAsync(_project)).Single().IsDeployed);

		File.WriteAllText(Path.Combine(folder, "plugin_one.dll"), "a newer dll with another size");

		Assert.IsFalse((await _service.ListAsync(_project)).Single().IsDeployed, "A newer library in the plugin folder is not deployed yet");
	}

	[TestMethod]
	public async Task ThePluginServicesRefuseAnEngineWithoutPlugins()
	{
		FixtureProject ten = _workspace.CreateProject(EngineIds.Ten, name: "Ten Project");
		Project project = Documents.ProjectOf(ten);

		foreach (Func<Task> call in new Func<Task>[]
		{
			() => _service.ListAsync(project),
			() => _service.InitializeAsync(project),
			() => _service.DeployAsync(project),
			() => _service.FindLibraryAsync(project, new PluginSource("x.zip", PluginSourceKind.Archive)),
			() => _service.InstallAsync(project, new PluginSource("x.zip", PluginSourceKind.Archive))
		})
		{
			PluginException exception = await Assert.ThrowsExceptionAsync<PluginException>(call);

			Assert.AreEqual(PluginProblem.NotSupported, exception.Problem);
		}
	}

	[TestMethod]
	public async Task APluginIsInstalledFromAZipFile_IntoAFolderNamedAfterItsLibrary_AndDeployed()
	{
		string zip = MakeZip("lanterns", ("plugin_lanterns.dll", "dll v1"), ("plugin_lanterns.btn", "NAME#Lantern Light Effects"), ("plugin_lanterns.script", "mnemonics"), ("docs/readme.txt", "docs"));
		var steps = new List<PluginProgress>();

		PluginInstallResult result = await _service.InstallAsync(_project, new PluginSource(zip, PluginSourceKind.Archive), new ImmediateProgress<PluginProgress>(steps.Add));

		Assert.AreEqual("Lantern Light Effects", result.Plugin.Name);
		Assert.AreEqual(Path.Combine(PluginsFolder, "plugin_lanterns"), result.Plugin.FolderPath);
		Assert.AreEqual(new PluginScriptRequest("plugin_lanterns"), result.Script);
		Assert.IsNull(result.DeployWarning);
		Assert.IsTrue(result.Plugin.IsDeployed);
		Assert.AreEqual("docs", File.ReadAllText(Path.Combine(PluginsFolder, "plugin_lanterns", "docs", "readme.txt")));
		Assert.AreEqual("dll v1", File.ReadAllText(Path.Combine(EngineFolder, "plugin_lanterns.dll")), "The library is in the engine folder");
		Assert.AreEqual("mnemonics", File.ReadAllText(Path.Combine(Mnemonics, "plugin_lanterns.script")), "The script file is in the folder of the plugin mnemonics");
		CollectionAssert.AreEqual(new[] { PluginStep.Reading, PluginStep.Copying, PluginStep.Deploying }, steps.Select(static step => step.Step).Distinct().ToArray());
		Assert.AreEqual(1.0, steps[^1].Fraction);
	}

	[TestMethod]
	public async Task AZipFileWithTheLibraryInAFolder_InstallsThatFolder_AndLeavesTheRestOut()
	{
		string zip = MakeZip("nested", ("Lanterns 1.2/plugin_nested.dll", "dll"), ("Lanterns 1.2/readme.txt", "readme"), ("Lanterns 1.2/sub/data.bin", "data"), ("Other/unrelated.txt", "no"), ("top.txt", "no"));

		PluginInstallResult result = await _service.InstallAsync(_project, new PluginSource(zip, PluginSourceKind.Archive));

		string folder = Path.Combine(PluginsFolder, "plugin_nested");

		Assert.AreEqual(folder, result.Plugin.FolderPath);
		Assert.IsTrue(File.Exists(Path.Combine(folder, "plugin_nested.dll")));
		Assert.IsTrue(File.Exists(Path.Combine(folder, "readme.txt")));
		Assert.IsTrue(File.Exists(Path.Combine(folder, "sub", "data.bin")));
		Assert.IsFalse(File.Exists(Path.Combine(folder, "unrelated.txt")));
		Assert.IsFalse(File.Exists(Path.Combine(PluginsFolder, "top.txt")));
	}

	[TestMethod]
	public async Task AFileThatAnotherProgramBlocksWhileTheArchiveIsExtracted_NamesTheFolderForTemporaryFiles()
	{
		string zip = MakeZip("blocked", ("plugin_blocked.dll", "dll"));
		var service = new PluginService(new ThrowingExtractor(new IOException("virus", unchecked((int)0x800700E1))), _recycler, _options);

		PluginException exception = await Assert.ThrowsExceptionAsync<PluginException>(() => service.InstallAsync(_project, new PluginSource(zip, PluginSourceKind.Archive)));

		Assert.AreEqual(PluginProblem.FileBlocked, exception.Problem);
		Assert.AreEqual(Path.Combine(Path.GetTempPath(), "tombide-plugin"), exception.Detail);
		Assert.IsFalse(Directory.Exists(Path.Combine(PluginsFolder, "plugin_blocked")), "Nothing reached the project.");
	}

	[TestMethod]
	public async Task AnIOExceptionThatIsNoBlockWhileTheArchiveIsExtracted_IsLeftAsItWas()
	{
		string zip = MakeZip("full", ("plugin_full.dll", "dll"));
		var service = new PluginService(new ThrowingExtractor(new IOException("There is not enough space on the disk.", unchecked((int)0x80070070))), _recycler, _options);

		IOException exception = await Assert.ThrowsExceptionAsync<IOException>(() => service.InstallAsync(_project, new PluginSource(zip, PluginSourceKind.Archive)));

		Assert.AreEqual(unchecked((int)0x80070070), exception.HResult);
	}

	[TestMethod]
	public void TheTextOfABlockedPlugin_NamesTheFolderInFull_AndTheOtherProblemsNameItsLastPart()
	{
		var text = new PluginErrorText(EchoLocalizer.Create());
		string folder = Path.Combine(_workspace.Root, "Plugins", "plugin_a");

		string blocked = text.Describe(new PluginException(PluginProblem.FileBlocked, folder, "log"));
		string failed = text.Describe(new PluginException(PluginProblem.InstallFailed, folder, "log"));

		StringAssert.StartsWith(blocked, "TombIDE.Shell.PluginManager.Error.FileBlocked(");
		StringAssert.Contains(blocked, folder, "The folder to allow in an antivirus is named in full.");
		StringAssert.StartsWith(failed, "TombIDE.Shell.PluginManager.Error.InstallFailed(plugin_a");
	}

	[TestMethod]
	[DataRow(0, PluginProblem.NoLibrary)]
	[DataRow(2, PluginProblem.SeveralLibraries)]
	public async Task AZipFileMustHaveOneLibrary(int count, PluginProblem expected)
	{
		string zip = MakeZip("bad", [.. Enumerable.Range(0, count).Select(i => ("plugin_" + i + ".dll", "dll")), ("readme.txt", "x")]);

		PluginException exception = await Assert.ThrowsExceptionAsync<PluginException>(() => _service.InstallAsync(_project, new PluginSource(zip, PluginSourceKind.Archive)));

		Assert.AreEqual(expected, exception.Problem);
		Assert.AreEqual(0, Directory.GetDirectories(PluginsFolder).Length, "Nothing was installed");
		Assert.IsFalse(File.Exists(Path.Combine(EngineFolder, "plugin_0.dll")));
	}

	[TestMethod]
	public async Task ALibraryThatIsNotNamedLikeAPluginIsNotAPlugin()
	{
		string zip = MakeZip("other", ("lib.dll", "dll"), ("Plugin_Upper.DLL", "dll"));

		PluginInstallResult result = await _service.InstallAsync(_project, new PluginSource(zip, PluginSourceKind.Archive));

		Assert.AreEqual("Plugin_Upper.DLL", result.Plugin.DllFileName, "The name pattern does not depend on the case");
	}

	[TestMethod]
	public async Task AFileThatIsNotAZipFile_OrIsNotThere_IsUnreadable()
	{
		string notZip = Path.Combine(_workspace.Root, "plain.zip");

		File.WriteAllText(notZip, "this is not a zip file");

		foreach (string path in new[] { notZip, Path.Combine(_workspace.Root, "missing.zip") })
		{
			PluginException exception = await Assert.ThrowsExceptionAsync<PluginException>(() => _service.InstallAsync(_project, new PluginSource(path, PluginSourceKind.Archive)));

			Assert.AreEqual(PluginProblem.SourceUnreadable, exception.Problem, path);
		}

		// The file that was not a zip file is not held open: the user can delete or replace it.
		File.Delete(notZip);
	}

	[TestMethod]
	public async Task AZipFileWhoseListOfEntriesIsDamaged_IsUnreadable()
	{
		string zip = MakeZip("damaged", ("plugin_damaged.dll", "dll"), ("readme.txt", "text"));
		byte[] bytes = File.ReadAllBytes(zip);

		// The end record is intact, so the file opens as a zip file; the first record of the list of entries (signature PK 1 2) is not one.
		int central = Enumerable.Range(0, bytes.Length - 4).First(index => bytes[index] == 0x50 && bytes[index + 1] == 0x4B && bytes[index + 2] == 0x01 && bytes[index + 3] == 0x02);

		bytes[central + 2] = 0x07;
		File.WriteAllBytes(zip, bytes);

		PluginException exception = await Assert.ThrowsExceptionAsync<PluginException>(() => _service.InstallAsync(_project, new PluginSource(zip, PluginSourceKind.Archive)));

		Assert.AreEqual(PluginProblem.SourceUnreadable, exception.Problem);
		Assert.IsFalse(Directory.Exists(Path.Combine(PluginsFolder, "plugin_damaged")));

		File.Delete(zip);
	}

	[TestMethod]
	public async Task AZipFileWithAnEntryThatLeavesThePluginFolderInstallsNothing()
	{
		// The legacy install wrote the entry wherever its name said: every entry is confined to the plugin folder.
		string zip = MakeZip("slip", ("Lanterns/plugin_slip.dll", "dll"), ("Lanterns/../../escaped.txt", "bad"), ("Lanterns/ok.txt", "ok"));
		string[] before = Scenarios.Snapshot(_fixture.Root);

		PluginException exception = await Assert.ThrowsExceptionAsync<PluginException>(() => _service.InstallAsync(_project, new PluginSource(zip, PluginSourceKind.Archive)));

		Assert.AreEqual(PluginProblem.UnsafeArchive, exception.Problem);
		CollectionAssert.AreEqual(before, Scenarios.Snapshot(_fixture.Root));
		Assert.IsFalse(File.Exists(Path.Combine(_workspace.Root, "escaped.txt")));
		Assert.IsFalse(File.Exists(Path.Combine(PluginsFolder, "escaped.txt")));
	}

	[TestMethod]
	[DataRow("plugin_a\\...dll")]
	[DataRow("plugin_a\\..dll")]
	[DataRow("plugin_a\\plugin_b.dll")]
	[DataRow("plugin_a:b.dll")]
	[DataRow("plugin_a..dll")]
	[DataRow("plugin_a .dll")]
	public async Task AZipFileWhoseLibraryCannotNameAFolder_InstallsNothing(string library)
	{
		string zip = Zips.MarkAsUnix(MakeZip("name", (library, "dll"), ("Script/Script.txt", "of the zip file"), ("other.txt", "of the zip file")));
		var source = new PluginSource(zip, PluginSourceKind.Archive);

		_ = WritePlugin("plugin_a");

		string[] before = Scenarios.Snapshot(_fixture.Root);

		Assert.AreEqual(PluginProblem.UnsafeArchive, (await Assert.ThrowsExceptionAsync<PluginException>(() => _service.InstallAsync(_project, source))).Problem);
		Assert.AreEqual(PluginProblem.UnsafeArchive, (await Assert.ThrowsExceptionAsync<PluginException>(() => _service.FindLibraryAsync(_project, source))).Problem);
		CollectionAssert.AreEqual(before, Scenarios.Snapshot(_fixture.Root));
	}

	[TestMethod]
	public async Task ASourceThatHasAnotherLibraryThanTheUserAgreedTo_InstallsNothing()
	{
		string zip = MakeZip("moss", ("plugin_moss.dll", "dll"));
		string[] before = Scenarios.Snapshot(_fixture.Root);

		PluginException exception = await Assert.ThrowsExceptionAsync<PluginException>(
			() => _service.InstallAsync(_project, new PluginSource(zip, PluginSourceKind.Archive) { ExpectedLibrary = "plugin_ferns.dll" }));

		Assert.AreEqual(PluginProblem.SourceChanged, exception.Problem);
		CollectionAssert.AreEqual(before, Scenarios.Snapshot(_fixture.Root));

		PluginInstallResult installed = await _service.InstallAsync(_project, new PluginSource(zip, PluginSourceKind.Archive) { ExpectedLibrary = "plugin_moss.dll" });

		Assert.AreEqual("plugin_moss", installed.Plugin.ScriptName);
	}

	[TestMethod]
	public async Task APluginIsInstalledFromAFolder_WithEverythingInIt_SubfoldersToo()
	{
		// The legacy install from a folder copied the files of its top level only; the install from a zip file kept the subfolders. Both keep them now.
		string source = Path.Combine(_workspace.Root, "downloaded", "Lanterns");

		_ = FixtureProjects.WriteText(source, "plugin_folder.dll", "dll");
		_ = FixtureProjects.WriteText(source, "plugin_folder.btn", "NAME#From A Folder");
		_ = FixtureProjects.WriteText(source, "sub/data.bin", "data");

		PluginInstallResult result = await _service.InstallAsync(_project, new PluginSource(source, PluginSourceKind.Folder));

		Assert.AreEqual("From A Folder", result.Plugin.Name);
		Assert.AreEqual("data", File.ReadAllText(Path.Combine(PluginsFolder, "plugin_folder", "sub", "data.bin")));
		Assert.IsTrue(Directory.Exists(source), "The source is left as it is");
	}

	[TestMethod]
	public async Task AFolderLinkInASourceFolderIsNotFollowed_SoNothingOutsideIsCopiedAndALoopEnds()
	{
		string source = Path.Combine(_workspace.Root, "downloaded", "Linked");
		string outside = Path.Combine(_workspace.Root, "Elsewhere");

		_ = FixtureProjects.WriteText(source, "plugin_linked.dll", "dll");
		_ = FixtureProjects.WriteText(source, "docs/readme.txt", "own");
		_ = FixtureProjects.WriteText(outside, "secret.txt", "not the plugin's");

		if (!Junctions.TryCreate(Path.Combine(source, "outside"), outside) || !Junctions.TryCreate(Path.Combine(source, "docs", "loop"), source))
			Assert.Inconclusive("A junction could not be made here.");

		PluginInstallResult result = await _service.InstallAsync(_project, new PluginSource(source, PluginSourceKind.Folder));

		string folder = Path.Combine(PluginsFolder, "plugin_linked");

		Assert.AreEqual(folder, result.Plugin.FolderPath);
		Assert.AreEqual("own", File.ReadAllText(Path.Combine(folder, "docs", "readme.txt")));
		Assert.IsFalse(Directory.Exists(Path.Combine(folder, "outside")), "A junction to another folder is not part of the plugin.");
		Assert.IsFalse(Directory.Exists(Path.Combine(folder, "docs", "loop")), "A junction back to the source would copy without end.");
	}

	[TestMethod]
	public async Task ASourceFolderThatHoldsTheStagingFolderIsNotCopiedIntoItself()
	{
		// The staging folder is in the temporary folder of the system; a plugin picked from the temporary folder itself holds it.
		string source = Path.Combine(_workspace.Root, "temp");
		string staging = Path.Combine(source, "tombide-plugin", "stage");

		_ = FixtureProjects.WriteText(source, "plugin_temp.dll", "dll");
		_ = FixtureProjects.WriteText(source, "other/file.txt", "text");

		string library = await new PluginInstaller(new ToolkitArchiveExtractor()).StageAsync(
			new PluginSource(source, PluginSourceKind.Folder),
			_project.Engine.Features.Plugins ?? throw new AssertFailedException("The engine has plugins."),
			staging,
			progress: null,
			CancellationToken.None);

		Assert.AreEqual("plugin_temp.dll", library);
		Assert.IsTrue(File.Exists(Path.Combine(staging, "other", "file.txt")));
		Assert.IsFalse(Directory.Exists(Path.Combine(staging, "tombide-plugin")), "The staging folder is not copied into itself.");
	}

	[TestMethod]
	public async Task ANewPluginThatCannotBeCopiedIntoTheProjectWhole_LeavesNoFolderBehind()
	{
		string zip = MakeZip("blocked", ("plugin_blocked.dll", "dll"), ("a.txt", "a"), ("sub/b.txt", "b"));
		string pluginFolder = Path.Combine(PluginsFolder, "plugin_blocked");
		string stagingRoot = Path.Combine(Path.GetTempPath(), "tombide-plugin");
		FileStream? held = null;
		string? staging = null;

		// When the copy into the project starts, the library in the staging folder is held: the folders and the other files are copied, then the copy fails.
		var progress = new ImmediateProgress<PluginProgress>(step =>
		{
			if (step is not { Step: PluginStep.Copying, CanCancel: false } || held is not null)
				return;

			// Other tests stage and delete their own folders meanwhile; a folder that goes away while it is listed is skipped.
			string library = Directory.EnumerateFiles(stagingRoot, "plugin_blocked.dll", new EnumerationOptions { RecurseSubdirectories = true }).Single();

			staging = Path.GetDirectoryName(library);
			held = new FileStream(library, FileMode.Open, FileAccess.Read, FileShare.None);
		});

		try
		{
			PluginException exception = await Assert.ThrowsExceptionAsync<PluginException>(() => _service.InstallAsync(_project, new PluginSource(zip, PluginSourceKind.Archive), progress));

			// A file that another program holds is the case of a security program that scans the new library: the message names the folder to allow.
			Assert.AreEqual(PluginProblem.FileBlocked, exception.Problem);
			Assert.AreEqual(pluginFolder, exception.Detail);
			Assert.IsNotNull(held, "The copy into the project was reached.");
			Assert.IsFalse(Directory.Exists(pluginFolder), "A plugin that was not copied whole is not left half-written in the project.");
			Assert.IsFalse(File.Exists(Path.Combine(EngineFolder, "plugin_blocked.dll")));
		}
		finally
		{
			held?.Dispose();

			if (staging is not null && Directory.Exists(staging))
				Directory.Delete(staging, recursive: true);
		}
	}

	[TestMethod]
	public async Task TheLibraryOfASourceIsFound_AndTheProjectIsNotChanged()
	{
		string folder = _workspace.PathOf("downloads/anything");

		_ = FixtureProjects.WriteText(folder, "plugin_ferns.dll", "dll");
		_ = FixtureProjects.WriteText(folder, "Readme.txt", "text");

		var fromFolder = new PluginSource(folder, PluginSourceKind.Folder);
		var fromZip = new PluginSource(MakeZip("ferns", ("Ferns/PLUGIN_Moss.dll", "dll"), ("Readme.txt", "text")), PluginSourceKind.Archive);

		Assert.AreEqual("plugin_ferns.dll", await _service.FindLibraryAsync(_project, fromFolder));
		Assert.AreEqual("PLUGIN_Moss.dll", await _service.FindLibraryAsync(_project, fromZip));
		Assert.AreEqual(0, (await _service.ListAsync(_project)).Count);

		// The file is free again.
		File.Delete(fromZip.Path);

		foreach ((PluginSource source, PluginProblem expected) in new[]
		{
			(fromZip, PluginProblem.SourceUnreadable),
			(fromZip with { Kind = PluginSourceKind.Folder }, PluginProblem.SourceUnreadable),
			(new PluginSource(MakeZip("none", ("Readme.txt", "text")), PluginSourceKind.Archive), PluginProblem.NoLibrary),
			(new PluginSource(MakeZip("two", ("plugin_a.dll", "dll"), ("plugin_b.dll", "dll")), PluginSourceKind.Archive), PluginProblem.SeveralLibraries)
		})
		{
			Assert.AreEqual(expected, (await Assert.ThrowsExceptionAsync<PluginException>(() => _service.FindLibraryAsync(_project, source))).Problem);
		}
	}

	[TestMethod]
	[DataRow(0, PluginProblem.NoLibrary)]
	[DataRow(2, PluginProblem.SeveralLibraries)]
	public async Task AFolderMustHaveOneLibrary(int count, PluginProblem expected)
	{
		string source = Path.Combine(_workspace.Root, "src");

		_ = FixtureProjects.WriteText(source, "readme.txt", "x");

		foreach (int i in Enumerable.Range(0, count))
			_ = FixtureProjects.WriteText(source, "plugin_" + i + ".dll", "dll");

		PluginException exception = await Assert.ThrowsExceptionAsync<PluginException>(() => _service.InstallAsync(_project, new PluginSource(source, PluginSourceKind.Folder)));

		Assert.AreEqual(expected, exception.Problem);

		PluginException missing = await Assert.ThrowsExceptionAsync<PluginException>(() => _service.InstallAsync(_project, new PluginSource(Path.Combine(_workspace.Root, "nowhere"), PluginSourceKind.Folder)));

		Assert.AreEqual(PluginProblem.SourceUnreadable, missing.Problem);
	}

	[TestMethod]
	public async Task InstallingAPluginAgainUpdatesItInPlace_AndKeepsTheFilesOfTheUser()
	{
		string folder = WritePlugin("plugin_again", "Old Name", dllText: "dll v1");

		_ = FixtureProjects.WriteText(folder, "settings.ini", "mine");

		string zip = MakeZip("again", ("plugin_again.dll", "dll v2"), ("plugin_again.btn", "NAME#New Name"));

		PluginInstallResult result = await _service.InstallAsync(_project, new PluginSource(zip, PluginSourceKind.Archive));

		Assert.AreEqual("New Name", result.Plugin.Name);
		Assert.AreEqual("dll v2", File.ReadAllText(Path.Combine(folder, "plugin_again.dll")));
		Assert.AreEqual("mine", File.ReadAllText(Path.Combine(folder, "settings.ini")));
		Assert.AreEqual("dll v2", File.ReadAllText(Path.Combine(EngineFolder, "plugin_again.dll")));
	}

	[TestMethod]
	public async Task InstallingAPluginFolderFromItself_ChangesNothingButDeploys()
	{
		string folder = WritePlugin("plugin_self", "Self");

		PluginInstallResult result = await _service.InstallAsync(_project, new PluginSource(folder, PluginSourceKind.Folder));

		Assert.AreEqual("Self", result.Plugin.Name);
		Assert.IsTrue(result.Plugin.IsDeployed);
	}

	[TestMethod]
	public async Task ACancellationBeforeTheFilesAreCopiedIntoTheProject_ChangesNothing()
	{
		string zip = MakeZip("cancel", ("plugin_cancel.dll", "dll"), ("a.txt", "a"));
		string[] before = Scenarios.Snapshot(_fixture.Root);
		using var cancel = new CancellationTokenSource();
		var progress = new ImmediateProgress<PluginProgress>(step =>
		{
			if (step is { Step: PluginStep.Copying, Fraction: >= 0.8 })
				cancel.Cancel();
		});

		await Cancellation.ExpectAsync(() => _service.InstallAsync(_project, new PluginSource(zip, PluginSourceKind.Archive), progress, cancel.Token));

		CollectionAssert.AreEqual(before, Scenarios.Snapshot(_fixture.Root));
		Assert.AreEqual(0, Directory.GetFiles(Mnemonics).Length);
	}

	[TestMethod]
	public async Task ALibraryThatIsInUseInTheEngineFolder_InstallsThePluginAndWarns()
	{
		_ = FixtureProjects.WriteText(EngineFolder, "plugin_busy.dll", "running");

		string zip = MakeZip("busy", ("plugin_busy.dll", "dll v2"));

		using var locked = new FileStream(Path.Combine(EngineFolder, "plugin_busy.dll"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

		PluginInstallResult result = await _service.InstallAsync(_project, new PluginSource(zip, PluginSourceKind.Archive));

		Assert.IsNotNull(result.DeployWarning);
		Assert.IsFalse(result.Plugin.IsDeployed, "Deploy puts it right once the game is closed");
		Assert.AreEqual("dll v2", File.ReadAllText(Path.Combine(PluginsFolder, "plugin_busy", "plugin_busy.dll")));

		PluginException exception = await Assert.ThrowsExceptionAsync<PluginException>(() => _service.DeployAsync(_project));

		Assert.AreEqual(PluginProblem.DeployFailed, exception.Problem);
	}

	[TestMethod]
	public async Task DeployingCopiesTheLibrariesAndTheScriptFiles_AndRemovesTheScriptFilesOfPluginsThatAreGone()
	{
		_ = WritePlugin("plugin_a", script: true);
		_ = WritePlugin("plugin_b");
		_ = FixtureProjects.WriteText(Path.Combine(PluginsFolder, "plugin_a"), "deep/plugin_deep.script", "nested script");
		_ = FixtureProjects.WriteText(Mnemonics, "plugin_gone.script", "stale");
		_ = FixtureProjects.WriteText(Mnemonics, "keywords.script", "not a plugin script");

		PluginDeployResult result = await _service.DeployAsync(_project);

		CollectionAssert.AreEquivalent(new[] { "plugin_a.dll", "plugin_b.dll" }, result.DeployedLibraries.ToArray());
		CollectionAssert.AreEqual(new[] { "plugin_a.script", "plugin_deep.script" }, result.SyncedScripts.ToArray());
		Assert.IsFalse(File.Exists(Path.Combine(Mnemonics, "plugin_gone.script")));
		Assert.IsTrue(File.Exists(Path.Combine(Mnemonics, "keywords.script")), "Only the script files of plugins are synchronized");
		Assert.AreEqual("script of plugin_a", File.ReadAllText(Path.Combine(Mnemonics, "plugin_a.script")));
		Assert.IsTrue(File.Exists(Path.Combine(EngineFolder, "plugin_b.dll")));
	}

	[TestMethod]
	public async Task TheScriptFilesWaitForTheNgCenterBuildThatRunsInTheFolderOfTheMnemonics()
	{
		_ = WritePlugin("plugin_a", script: true);

		// The folder of the mnemonics is the folder of NG Center: a build of another project stages its own plugin scripts there and reads them while it runs.
		using var entered = new ManualResetEventSlim();
		using var release = new ManualResetEventSlim();
		var build = new Thread(() =>
		{
			using IDisposable turn = NgCenterGate.Enter(Mnemonics, CancellationToken.None);

			entered.Set();
			release.Wait();
		});

		build.Start();
		entered.Wait();

		try
		{
			Task<PluginDeployResult> deploy = _service.DeployAsync(_project);

			await Task.Delay(300);

			Assert.IsFalse(deploy.IsCompleted, "The deploy waits for the build.");
			Assert.IsFalse(File.Exists(Path.Combine(Mnemonics, "plugin_a.script")));

			release.Set();

			PluginDeployResult result = await deploy;

			CollectionAssert.AreEqual(new[] { "plugin_a.script" }, result.SyncedScripts.ToArray());
		}
		finally
		{
			release.Set();
			build.Join();
		}
	}

	[TestMethod]
	public async Task AnIdeWithoutAMnemonicsFolderHasNothingToSynchronize()
	{
		Directory.Delete(Mnemonics, recursive: true);

		_ = WritePlugin("plugin_a", script: true);

		PluginDeployResult result = await _service.DeployAsync(_project);

		Assert.AreEqual(0, result.SyncedScripts.Count);
		Assert.AreEqual(1, result.DeployedLibraries.Count);
		Assert.IsFalse(Directory.Exists(Mnemonics), "The folder of the IDE is not made by a project");
	}

	[TestMethod]
	public async Task RemovingAPluginMovesItsLibraryAndItsFolderIntoTheRecycleBin_AndItsScriptFilesLeaveTheMnemonics()
	{
		_ = WritePlugin("plugin_keep", script: true);
		_ = WritePlugin("plugin_drop", "Dropped", script: true);

		_ = await _service.DeployAsync(_project);

		PluginInfo drop = (await _service.ListAsync(_project)).Single(plugin => plugin.ScriptName == "plugin_drop");
		PluginRemoveResult result = await _service.RemoveAsync(_project, drop);

		Assert.AreEqual("Dropped", result.RemovedName);
		Assert.IsNull(result.DeployWarning);
		CollectionAssert.AreEqual(new[] { Path.Combine(EngineFolder, "plugin_drop.dll"), drop.FolderPath }, _recycler.Recycled.ToArray(), "The library, then the folder");
		Assert.IsFalse(File.Exists(Path.Combine(EngineFolder, "plugin_drop.dll")));
		Assert.IsFalse(Directory.Exists(drop.FolderPath));
		Assert.IsFalse(File.Exists(Path.Combine(Mnemonics, "plugin_drop.script")));
		Assert.IsTrue(File.Exists(Path.Combine(Mnemonics, "plugin_keep.script")));
		Assert.AreEqual("plugin_keep.dll", (await _service.ListAsync(_project)).Single().DllFileName);
	}

	[TestMethod]
	public async Task TheLibraryThatLeavesTheEngineFolderIsTheOneOfThePluginFolder_NotTheOneThatTheCallerNames()
	{
		_ = WritePlugin("plugin_drop", "Dropped");
		_ = await _service.DeployAsync(_project);

		string engineExecutable = FixtureProjects.WriteText(EngineFolder, "engine.exe", "engine");
		PluginInfo listed = (await _service.ListAsync(_project)).Single();
		PluginInfo wrong = listed with { DllPath = Path.Combine(listed.FolderPath, "engine.exe") };

		_ = await _service.RemoveAsync(_project, wrong);

		CollectionAssert.AreEqual(new[] { Path.Combine(EngineFolder, "plugin_drop.dll"), listed.FolderPath }, _recycler.Recycled.ToArray());
		Assert.AreEqual("engine", File.ReadAllText(engineExecutable), "A file of the engine that the record names is not touched");
	}

	[TestMethod]
	public async Task APluginThatIsNotInThePluginsFolderIsNeverRemoved()
	{
		string outside = Path.Combine(_workspace.Root, "elsewhere");

		_ = FixtureProjects.WriteText(outside, "plugin_x.dll", "dll");

		foreach (string folder in new[] { outside, PluginsFolder, _fixture.Root })
		{
			var plugin = new PluginInfo(Path.Combine(folder, "plugin_x.dll"), folder, null, null, null, false);

			PluginException exception = await Assert.ThrowsExceptionAsync<PluginException>(() => _service.RemoveAsync(_project, plugin));

			Assert.AreEqual(PluginProblem.RemoveFailed, exception.Problem, folder);
		}

		Assert.AreEqual(0, _recycler.Recycled.Count);
		Assert.IsTrue(Directory.Exists(outside));
	}

	[TestMethod]
	public async Task APluginWhoseFileIsInUseCannotBeRemoved()
	{
		_ = WritePlugin("plugin_busy");

		PluginInfo plugin = (await _service.ListAsync(_project)).Single();

		_recycler.Fail = true;

		PluginException exception = await Assert.ThrowsExceptionAsync<PluginException>(() => _service.RemoveAsync(_project, plugin));

		Assert.AreEqual(PluginProblem.RemoveFailed, exception.Problem);
		Assert.IsTrue(Directory.Exists(plugin.FolderPath));
	}

	[TestMethod]
	public async Task AProjectWithoutAPluginsFolderGetsOne_AndAnEmptyOneStaysEmpty()
	{
		Directory.Delete(PluginsFolder);

		PluginMigrationResult result = await _service.InitializeAsync(_project);

		Assert.IsTrue(Directory.Exists(PluginsFolder));
		Assert.IsFalse(result.HasPlugins);
		Assert.AreEqual(0, Directory.GetFileSystemEntries(PluginsFolder).Length);
	}

	[TestMethod]
	public async Task ThePluginsOfAnOlderInstallAreTakenFromTheArchiveAndFromTheIde_WhenThePluginsFolderIsEmpty()
	{
		// The engine folder says which plugins the project uses (their libraries); the archive and the plugins that shipped inside the IDE have their files.
		_ = FixtureProjects.WriteText(EngineFolder, "plugin_one.dll", "engine dll");
		_ = FixtureProjects.WriteText(EngineFolder, "plugin_two.dll", "engine dll");
		_ = FixtureProjects.WriteText(EngineFolder, "plugin_three.dll", "engine dll");
		_ = FixtureProjects.WriteText(EngineFolder, "other.dll", "not a plugin");

		_ = Zips.Write(
			Path.Combine(EngineFolder, "plugins.parc"),
			[
				("plugin_one\\plugin_one.dll", "from the archive"),
				("plugin_one\\plugin_one.btn", "NAME#One"),
				("plugin_two\\plugin_two.dll", "from the archive"),
				("plugin_unused\\plugin_unused.dll", "no library in the engine folder")
			]);

		_ = FixtureProjects.WriteText(Bundled, "plugin_two/plugin_two.dll", "from the IDE");
		_ = FixtureProjects.WriteText(Bundled, "plugin_three/plugin_three.dll", "from the IDE");
		_ = FixtureProjects.WriteText(Bundled, "plugin_four/plugin_four.dll", "the engine folder does not have it");

		PluginMigrationResult result = await _service.InitializeAsync(_project);

		CollectionAssert.AreEqual(new[] { "plugin_one" }, result.FromArchive.ToArray());
		CollectionAssert.AreEqual(new[] { "plugin_three", "plugin_two" }, result.FromIde.ToArray(), "A plugin that both have is listed under the IDE, which wins");
		Assert.AreEqual("from the archive", File.ReadAllText(Path.Combine(PluginsFolder, "plugin_one", "plugin_one.dll")));
		Assert.AreEqual("from the IDE", File.ReadAllText(Path.Combine(PluginsFolder, "plugin_two", "plugin_two.dll")));
		Assert.IsFalse(Directory.Exists(Path.Combine(PluginsFolder, "plugin_unused")));
		Assert.IsFalse(Directory.Exists(Path.Combine(PluginsFolder, "plugin_four")));
		Assert.AreEqual("One", (await _service.ListAsync(_project)).Single(plugin => plugin.ScriptName == "plugin_one").Name);
	}

	[TestMethod]
	public async Task ThePluginsFolderThatHasFilesIsLeftAlone()
	{
		_ = WritePlugin("plugin_mine");
		_ = FixtureProjects.WriteText(EngineFolder, "plugin_other.dll", "engine dll");
		_ = FixtureProjects.WriteText(Bundled, "plugin_other/plugin_other.dll", "from the IDE");

		PluginMigrationResult result = await _service.InitializeAsync(_project);

		Assert.IsFalse(result.HasPlugins);
		Assert.IsFalse(Directory.Exists(Path.Combine(PluginsFolder, "plugin_other")));
	}

	[TestMethod]
	public async Task ABrokenArchiveOfAnOlderInstallDoesNotKeepTheProjectFromOpening()
	{
		_ = FixtureProjects.WriteText(EngineFolder, "plugin_one.dll", "engine dll");
		_ = FixtureProjects.WriteText(EngineFolder, "plugins.parc", "this is not a zip file");
		_ = FixtureProjects.WriteText(Bundled, "plugin_one/plugin_one.dll", "from the IDE");

		PluginMigrationResult result = await _service.InitializeAsync(_project);

		CollectionAssert.AreEqual(Array.Empty<string>(), result.FromArchive.ToArray());
		CollectionAssert.AreEqual(new[] { "plugin_one" }, result.FromIde.ToArray(), "The plugins of the IDE are still taken");
	}

	[TestMethod]
	public async Task AnEntryOfTheOldArchiveThatLeavesThePluginsFolderIsNotExtracted()
	{
		// The legacy migration extracted the entries of the archive without a check.
		_ = FixtureProjects.WriteText(EngineFolder, "plugin_one.dll", "engine dll");

		_ = Zips.Write(Path.Combine(EngineFolder, "plugins.parc"), [("plugin_one\\plugin_one.dll", "ok"), ("plugin_one\\..\\..\\escaped.txt", "bad")]);

		PluginMigrationResult result = await _service.InitializeAsync(_project);

		Assert.AreEqual(0, result.FromArchive.Count, "An archive with an unsafe entry gives nothing");
		Assert.IsFalse(File.Exists(Path.Combine(_fixture.Root, "escaped.txt")));
		Assert.IsFalse(File.Exists(Path.Combine(PluginsFolder, "plugin_one", "plugin_one.dll")));
	}

	[TestMethod]
	public void ADroppedPathIsAFolderOrAZipFile()
	{
		string zip = MakeZip("drop", ("plugin_x.dll", "dll"));
		string text = Path.Combine(_workspace.Root, "notes.txt");

		File.WriteAllText(text, "x");

		Assert.AreEqual(new PluginSource(zip, PluginSourceKind.Archive), PluginSource.FromDroppedPath(zip));
		Assert.AreEqual(new PluginSource(_workspace.Root, PluginSourceKind.Folder), PluginSource.FromDroppedPath(_workspace.Root));
		Assert.IsNull(PluginSource.FromDroppedPath(text));
		Assert.IsNull(PluginSource.FromDroppedPath(Path.Combine(_workspace.Root, "nothing.zip")));
	}

	[TestMethod]
	public void OnlyTheEngineThatHasPluginsHasALayout()
	{
		foreach (EngineDefinition engine in EngineCatalog.BuiltIn.Engines)
			Assert.AreEqual(engine.Features.SupportsPlugins, engine.Features.Plugins is not null, engine.Id);

		PluginLayout layout = EngineCatalog.BuiltIn.Get(TombIDE.Core.Engines.EngineIds.Trng).Features.Plugins!;

		Assert.AreEqual("plugin_*.dll", layout.DllPattern);
		Assert.AreEqual("plugin_*.script", layout.ScriptPattern);
		Assert.AreEqual("NAME#", layout.NameLinePrefix);
		Assert.AreEqual("plugins.parc", layout.LegacyArchiveName);
		Assert.AreEqual(".md", layout.MarkdownDescriptionExtension);
		Assert.AreEqual(".txt", layout.TextDescriptionExtension);
		Assert.AreEqual(1, layout.DownloadSources.Count, "The engine has one place to download plugins.");
		Assert.IsTrue(layout.DownloadSources.All(static source => source.Label.Length > 0 && source.Address.StartsWith("https://", StringComparison.Ordinal)));
	}

	private sealed class RecordingRecycler : IFolderRecycler
	{
		public List<string> Recycled { get; } = [];

		public bool Fail { get; set; }

		public void Recycle(string folder)
		{
			if (Fail)
				throw new IOException("A file is in use.");

			Recycled.Add(folder);
			Directory.Delete(folder, recursive: true);
		}

		public void RecycleFile(string file)
		{
			if (Fail)
				throw new IOException("A file is in use.");

			Recycled.Add(file);
			File.Delete(file);
		}
	}

	// An extractor whose every extraction fails with one exception, for a failure that a real disk makes only by chance.
	private sealed class ThrowingExtractor(Exception exception) : IArchiveExtractor
	{
		public Task<ArchiveExtractionResult> ExtractAsync(IEnumerable<ZipArchiveEntry> entries, string targetDirectory, ArchiveExtractionOptions? options = null, IProgress<ArchiveExtractionProgress>? progress = null, CancellationToken cancellationToken = default)
			=> Task.FromException<ArchiveExtractionResult>(exception);

		public Task<ArchiveExtractionResult> ExtractArchivesAsync(IReadOnlyList<string> archivePaths, string targetDirectory, ArchiveExtractionOptions? options = null, IProgress<ArchiveExtractionProgress>? progress = null, CancellationToken cancellationToken = default)
			=> Task.FromException<ArchiveExtractionResult>(exception);
	}
}
