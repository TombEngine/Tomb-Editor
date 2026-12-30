using TombIDE.Core.Engines;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.Tests.Support;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.LevelManager;

/// <summary>
/// Level folders that are links, or have links in them: a link is renamed itself and never deleted, and what it leads to is never touched. The project has no engine, so the tests run where symbolic links
/// can be made too.
/// </summary>
[TestClass]
public class LevelFolderLinkTests
{
	private readonly LevelRenamer _renamer = new();
	private readonly Recycler _recycler = new();

	private string _parent = string.Empty;
	private string _elsewhere = string.Empty;
	private Project _project = null!;

	[TestInitialize]
	public async Task CreateProject()
	{
		_parent = Directory.CreateTempSubdirectory("tombide-links-").FullName;
		_elsewhere = Path.Combine(_parent, "Elsewhere");

		WriteLevel(_elsewhere, "Linked");
		WriteLevel(PathOf("Garden"), "Garden");

		if (!Junctions.TryCreate(PathOf("Linked"), _elsewhere))
			Assert.Inconclusive("This machine cannot make a junction.");

		var document = new ProjectDocument
		{
			Name = "Fixture",
			Engine = EngineIds.Trle,
			LevelsFolder = "Levels",
			Levels = [new LevelEntry("Garden", "Levels/Garden", null), new LevelEntry("Linked", "Levels/Linked", null)]
		};

		_project = new Project(Path.Combine(_parent, "Project", "Fixture.trproj"), document, EngineCatalog.BuiltIn.Get(EngineIds.Trle));
		await new ProjectFileWriter().WriteAsync(_project.FilePath, document);
	}

	[TestCleanup]
	public void DeleteProject()
	{
		string recycled = Path.Combine(_parent, "Project", "Bin1");

		// First the links: on Windows, the recursive delete fails at a junction.
		foreach (string link in new[] { PathOf("Linked"), PathOf("Fern"), PathOf("linked"), Path.Combine(PathOf("Garden"), "Textures"), Path.Combine(PathOf("Court"), "Textures"), Path.Combine(recycled, "Textures") })
			Junctions.Delete(link);

		Directory.Delete(_parent, recursive: true);
	}

	private string PathOf(string level)
		=> Path.Combine(_parent, "Project", "Levels", level);

	private static void WriteLevel(string folder, string name)
	{
		_ = Directory.CreateDirectory(folder);
		File.WriteAllText(Path.Combine(folder, name + ".prj2"), name);
	}

	private static ProjectLevel Find(Project project, string name)
		=> project.ListLevels().Single(level => level.Name == name);

	[TestMethod]
	public async Task ALinkStaysWhenItsLevelIsDeleted_AndSoDoesWhatItLeadsTo()
	{
		ProjectLevel level = Find(_project, "Linked");
		var list = new LevelListService(_recycler);
		string[] before = Scenarios.Contents(_elsewhere);

		Assert.AreEqual(LevelFolderFate.Link, LevelRemovalPlan.For(_project, level).Folder);

		LevelOperationException refused = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => list.RemoveAsync(_project, level, deleteFiles: true));

		Assert.AreEqual(LevelProblem.FolderIsLink, refused.Problem);

		LevelRemovalResult result = await list.RemoveAsync(_project, level, deleteFiles: false);

		Assert.AreEqual("Garden", result.Project.ListLevels().Single().Name);
		Assert.AreEqual(0, _recycler.Recycled);
		Assert.IsTrue(File.Exists(Path.Combine(PathOf("Linked"), "Linked.prj2")));
		CollectionAssert.AreEqual(before, Scenarios.Contents(_elsewhere));
	}

	[TestMethod]
	[DataRow("Levels/Linked/Deep")]
	[DataRow("Levels/linked/Deep/Below")]
	public async Task AFolderBelowALinkStaysWhenItsLevelIsDeleted(string folder)
	{
		if (!OperatingSystem.IsWindows())
			folder = folder.Replace("linked", "Linked", StringComparison.Ordinal);

		WriteLevel(Path.Combine(_elsewhere, "Deep", "Below"), "Deep");
		_project = _project.WithDocument(_project.Document with { Levels = [new LevelEntry("Deep", folder, null)] });
		await new ProjectFileWriter().WriteAsync(_project.FilePath, _project.Document);

		ProjectLevel level = Find(_project, "Deep");
		var list = new LevelListService(_recycler);
		string[] before = Scenarios.Contents(_elsewhere);

		Assert.AreEqual(new LevelRemovalPlan(LevelFolderFate.Link), LevelRemovalPlan.For(_project, level));
		Assert.AreEqual(LevelProblem.FolderIsLink, (await Assert.ThrowsExceptionAsync<LevelOperationException>(() => list.RemoveAsync(_project, level, deleteFiles: true))).Problem);

		LevelRemovalResult result = await list.RemoveAsync(_project, level, deleteFiles: false);

		Assert.AreEqual(0, result.Project.ListLevels().Count);
		Assert.AreEqual(0, _recycler.Recycled);
		CollectionAssert.AreEqual(before, Scenarios.Contents(_elsewhere));
	}

	[TestMethod]
	public async Task ALinkOnTheWayToTheLevelsFolderIsNoReasonToKeepALevel()
	{
		string way = Path.Combine(_parent, "Way");

		Assert.IsTrue(Junctions.TryCreate(way, Path.Combine(_parent, "Project", "Levels")));

		try
		{
			// The levels folder that the user chose is a link itself.
			_project = _project.WithDocument(_project.Document with { LevelsFolder = "../Way", Levels = [new LevelEntry("Garden", "../Way/Garden", null)] });
			await new ProjectFileWriter().WriteAsync(_project.FilePath, _project.Document);

			ProjectLevel level = Find(_project, "Garden");

			Assert.AreEqual(new LevelRemovalPlan(LevelFolderFate.Recycled), LevelRemovalPlan.For(_project, level));

			_ = await new LevelListService(_recycler).RemoveAsync(_project, level, deleteFiles: true);

			Assert.IsFalse(Directory.Exists(PathOf("Garden")));
		}
		finally
		{
			Junctions.Delete(way);
		}
	}

	[TestMethod]
	public async Task ALevelBehindALinkComesBackWithTheNextScan_AndItsFilesStayAsTheyAre()
	{
		ProjectLevel level = Find(_project, "Linked");

		Assert.IsTrue(LevelRemovalPlan.For(_project, level).ComesBack);

		LevelRemovalResult result = await new LevelListService(_recycler).RemoveAsync(_project, level, deleteFiles: false);
		string[] before = Scenarios.Contents(_elsewhere);
		LevelScanResult scan = await new LevelFolderScanner().ScanAsync(result.Project);

		Assert.AreEqual("Linked", scan.AddedLevels.Single().Name);
		Assert.AreEqual(0, scan.Failures.Count, "The file is no level, so an attempt to change it fails.");
		Assert.AreEqual("Linked", scan.KeptSettings.Single().Name);
		CollectionAssert.AreEqual(before, Scenarios.Contents(_elsewhere));

		LevelScanResult again = await new LevelFolderScanner().ScanAsync(scan.Project);

		Assert.AreEqual((0, 0), (again.AddedLevels.Count, again.KeptSettings.Count), "It is told once.");
	}

	[TestMethod]
	[DataRow("$(GameDirectory)/", "tomb4.exe")]
	[DataRow("$(LevelDirectory)/../../Engine/", "TOMB4.EXE")]
	[DataRow("", "tomb4.exe")]
	public async Task ALevelBehindALinkThatIsSetForTheProjectInAnotherWayIsNotReported(string prefix, string executable)
	{
		string engine = Path.Combine(_parent, "Project", "Engine");

		if (prefix.Length == 0)
			prefix = engine + Path.DirectorySeparatorChar;

		LevelScanResult scan = await ScanLinkedLevelAsync(EngineIds.Trle, settings =>
		{
			settings.GameDirectory = engine;
			settings.GameExecutableFilePath = prefix + executable;
			settings.ScriptDirectory = prefix + Path.GetRelativePath(engine, _project.ScriptDirectory);
			settings.GameLevelFilePath = prefix + "data/" + Path.GetFileName(settings.GameLevelFilePath);
		});

		Assert.AreEqual((1, 0), (scan.AddedLevels.Count, scan.KeptSettings.Count));
	}

	// The level editor writes its default script folder into every level, and shows and reads it only for the engines whose levels name one.
	[TestMethod]
	[DataRow(EngineIds.Trle, 0)]
	[DataRow(EngineIds.Trng, 1)]
	public async Task TheDefaultScriptFolderOfALevelBehindALinkIsReportedOnlyWhereALevelNamesIt(string engineId, int reported)
	{
		LevelScanResult scan = await ScanLinkedLevelAsync(engineId, static settings => settings.ScriptDirectory = new LevelSettings().ScriptDirectory);

		Assert.AreEqual((1, reported), (scan.AddedLevels.Count, scan.KeptSettings.Count));
	}

	// Scans a project whose linked level has the settings of the project, apart from the change.
	private async Task<LevelScanResult> ScanLinkedLevelAsync(string engineId, Action<LevelSettings> change)
	{
		string file = Path.Combine(PathOf("Linked"), "Linked.prj2");
		string engine = Path.Combine(_parent, "Project", "Engine");

		_ = Directory.CreateDirectory(engine);
		File.WriteAllText(Path.Combine(engine, "tomb4.exe"), string.Empty);
		_ = Prj2Fixtures.Write(file);
		_project = new Project(_project.FilePath, _project.Document with { Engine = engineId, Levels = [_project.Document.Levels[0]] }, EngineCatalog.BuiltIn.Get(engineId));
		await new ProjectFileWriter().WriteAsync(_project.FilePath, _project.Document);
		_ = Prj2GameSettings.Update(file, _project);

		Level level = Prj2Loader.LoadFromPrj2(file, null, CancellationToken.None, new Prj2Loader.Settings());

		change(level.Settings);
		Prj2Writer.SaveToPrj2(file, level);

		return await new LevelFolderScanner().ScanAsync(_project);
	}

	[TestMethod]
	public async Task OnlyALevelBehindALinkThatIsSetForAnotherGameIsReported()
	{
		string prj2 = Path.Combine(_elsewhere, "Linked.prj2");
		string engine = Path.Combine(_parent, "Project", "Engine");

		_ = Directory.CreateDirectory(engine);
		File.WriteAllText(Path.Combine(engine, "tomb4.exe"), string.Empty);
		_ = Prj2Fixtures.Write(prj2);
		_project = new Project(_project.FilePath, _project.Document with { Levels = [_project.Document.Levels[0]] }, _project.Engine);
		await new ProjectFileWriter().WriteAsync(_project.FilePath, _project.Document);

		byte[] before = File.ReadAllBytes(prj2);

		Assert.AreEqual("Linked", (await new LevelFolderScanner().ScanAsync(_project)).KeptSettings.Single().Name);
		CollectionAssert.AreEqual(before, File.ReadAllBytes(prj2));

		await new ProjectFileWriter().WriteAsync(_project.FilePath, _project.Document);
		Assert.IsTrue(Prj2GameSettings.Update(Path.Combine(PathOf("Linked"), "Linked.prj2"), _project).IsWritten);

		LevelScanResult scan = await new LevelFolderScanner().ScanAsync(_project);

		Assert.AreEqual((1, 0), (scan.AddedLevels.Count, scan.KeptSettings.Count));
	}

	[TestMethod]
	public void AFolderThatTheLinkOfAnotherLevelLeadsTo_IsNotOfOneLevelAlone()
	{
		Junctions.Delete(PathOf("Linked"));
		Assert.AreEqual(LevelFolderFate.Recycled, LevelRemovalPlan.For(_project, Find(_project, "Garden")).Folder);

		Assert.IsTrue(Junctions.TryCreate(PathOf("Linked"), PathOf("Garden")));
		Assert.AreEqual(new LevelRemovalPlan(LevelFolderFate.Shared, "Linked") { ComesBack = true }, LevelRemovalPlan.For(_project, Find(_project, "Garden")));
	}

	[TestMethod]
	[DataRow("Fern")]
	[DataRow("linked")]
	public async Task ALinkIsRenamedItself(string newName)
	{
		string[] before = Scenarios.Contents(_elsewhere);
		LevelRenameResult result = await _renamer.RenameAsync(_project, Find(_project, "Linked"), new LevelRenameRequest(newName, RenameFolder: true, RenameScriptEntries: false));

		Assert.AreEqual(newName, Path.GetFileName(Directory.GetDirectories(PathOf("."), newName).Single()));
		Assert.AreEqual(LevelFolderFate.Link, LevelRemovalPlan.For(result.Project, result.Level).Folder, "The link is still a link.");
		Assert.IsTrue(File.Exists(Path.Combine(result.Level.Directory, "Linked.prj2")));
		CollectionAssert.AreEqual(before, Scenarios.Contents(_elsewhere));
	}

	[TestMethod]
	public async Task ALinkInALevelFolderGoesWithTheFolder_AndIsNoReasonToKeepIt()
	{
		string textures = Path.Combine(_parent, "Textures");

		WriteLevel(textures, "Other");
		Assert.IsTrue(Junctions.TryCreate(Path.Combine(PathOf("Garden"), "Textures"), textures));

		string[] before = Scenarios.Contents(textures);
		LevelRenameResult result = await _renamer.RenameAsync(_project, Find(_project, "Garden"), new LevelRenameRequest("Court", RenameFolder: true, RenameScriptEntries: false));

		Assert.IsTrue(File.Exists(Path.Combine(PathOf("Court"), "Textures", "Other.prj2")));
		Assert.IsFalse(Directory.Exists(PathOf("Garden")));

		_ = await new LevelListService(_recycler).RemoveAsync(result.Project, result.Level, deleteFiles: true);

		Assert.AreEqual(1, _recycler.Recycled);
		Assert.IsFalse(Directory.Exists(PathOf("Court")));
		CollectionAssert.AreEqual(before, Scenarios.Contents(textures));
	}

	// Moves the folder away as a whole, as the recycle bin does.
	private sealed class Recycler : IFolderRecycler
	{
		public int Recycled { get; private set; }

		public void Recycle(string folder)
		{
			Recycled++;
			Directory.Move(folder, Path.Combine(Path.GetDirectoryName(folder)!, "..", "Bin" + Recycled));
		}

		public void RecycleFile(string file)
			=> throw new NotSupportedException();
	}
}
