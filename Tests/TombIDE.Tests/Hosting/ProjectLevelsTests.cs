using Nickelony.Toolkit.AsyncCoordination.Wpf;
using System.Windows.Interop;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Sessions;
using TombIDE.Core.Tests.Shell;
using TombIDE.ExtensionHosting;
using TombIDE.Extensions;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Tests.Infrastructure;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Workbench.LevelFiles;
using EngineIds = TombIDE.Fixtures.EngineIds;
using ProjectLevel = TombIDE.Core.Projects.ProjectLevel;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// The levels of the open projects as extensions change them, over a whole shell with the pages of the program: what is changed, what is refused before anything is written, and what is told after a failure.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ProjectLevelsTests
{
	private readonly RecordingScriptRequests _scripts = new() { Status = new LevelScriptStatus(false, false) };

	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
	{
		_parts = new ShellParts(static self => self.StandardPages());
		_parts.Studios.Configure = studio => studio.ScriptRequests = _scripts;
	}

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private ProjectLevels CreateLevels(ILevelList? list = null, ILevelRenamer? renamer = null, ProjectOpening? opening = null, ILevelImporter? importer = null)
	{
		LevelManagerServices services = _parts.LevelServices;

		return new ProjectLevels(
			opening ?? new ProjectOpening(_parts.Shell, _parts.Text),
			new LevelSteps(services.Creator, importer ?? services.Importer, list ?? services.Levels, renamer ?? services.Renamer),
			_parts.Prompts,
			_parts.Text,
			UiDispatcher.FromCurrent());
	}

	private ProjectId Open(string name, out ProjectSessionViewModel session)
	{
		session = WpfTestHost.Await(_parts.OpenAsync(name, EngineIds.Ten));
		WpfTestHost.Await(session.WhenStartedAsync());

		return new ProjectId(session.Session.Id);
	}

	private static string Names(ProjectSessionViewModel session)
		=> string.Join(", ", session.Session.Project.ListLevels().Select(static level => level.Name));

	private static string FolderOf(ProjectSessionViewModel session, string name)
		=> session.Session.Project.ListLevels().Single(level => level.Name == name).Directory;

	private static void Check(string reason, RefusalKind kind, Task<LevelOutcome> refused)
	{
		LevelOutcome outcome = WpfTestHost.Await(refused);

		Assert.AreEqual((OutcomeKind.Refused, kind), (outcome.Kind, outcome.Refusal), outcome.Reason);
		StringAssert.Contains(outcome.Reason, reason);
	}

	[TestMethod]
	[Timeout(120000)]
	public void ALevelIsMadeAndCanBeFilledFromATemplate() => WpfTestHost.Run(() =>
	{
		ProjectLevels levels = CreateLevels();
		ProjectId id = Open("First", out ProjectSessionViewModel session);

		LevelOutcome outcome = WpfTestHost.Await(levels.CreateAsync(id, new NewLevel("Old Mill") { ScriptEntry = new LevelScriptEntry { AmbientSound = 4 } }));

		Assert.AreEqual((OutcomeKind.Done, null, 0), (outcome.Kind, outcome.Reason, outcome.Warnings.Count));
		Assert.AreEqual(("Old Mill", Path.Combine(session.Session.Project.LevelsDirectory, "Old Mill")), (outcome.Level!.Name, outcome.Level.Folder));
		Assert.AreEqual("Old_Mill.prj2", Path.GetFileName(outcome.Level.FileName));
		Assert.IsTrue(File.Exists(outcome.Level.FileName));
		Assert.AreEqual("Moss Garden, Salt Cellar, Harbor Vault, Old Mill", Names(session));
		CollectionAssert.Contains(_scripts.Calls, "register Old Mill");

		_scripts.Calls.Clear();
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(levels.CreateAsync(id, new NewLevel("Quiet"))).Kind);
		Assert.AreEqual(0, _scripts.Calls.Count(static call => call.StartsWith("register", StringComparison.Ordinal)));
		Assert.IsFalse(session.HasOperation);
	});

	[TestMethod]
	[Timeout(120000)]
	public void ALevelThatTheScriptsDidNotTakeIsThereWithAWarning() => WpfTestHost.Run(() =>
	{
		ProjectLevels levels = CreateLevels();
		ProjectId id = Open("First", out ProjectSessionViewModel session);

		_scripts.RegisterFailure = new IOException("No luck.");

		LevelOutcome outcome = WpfTestHost.Await(levels.CreateAsync(id, new NewLevel("Old Mill") { ScriptEntry = new LevelScriptEntry() }));

		Assert.AreEqual((OutcomeKind.Done, 1), (outcome.Kind, outcome.Warnings.Count));
		StringAssert.Contains(outcome.Warnings[0], "ScriptsFailed");
		StringAssert.EndsWith(Names(session), "Old Mill");
	});

	[TestMethod]
	[Timeout(120000)]
	public void WhatCannotBeMadeIsRefusedBeforeAnythingIsWritten() => WpfTestHost.Run(() =>
	{
		ProjectLevels levels = CreateLevels();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string file = File.ReadAllText(session.ProjectFile);
		string[] folders = Directory.GetDirectories(session.Session.Project.LevelsDirectory);

		Check("NameInUse", RefusalKind.NotPossible, levels.CreateAsync(id, new NewLevel("moss garden")));
		Check("InvalidName", RefusalKind.NotPossible, levels.CreateAsync(id, new NewLevel(";;")));
		Check("DataFileNameNotPlainText", RefusalKind.NotPossible, levels.CreateAsync(id, new NewLevel("Mill") { DataFileName = "\u0416" }));
		Check("AmbientSound", RefusalKind.NotPossible, levels.CreateAsync(id, new NewLevel("Mill") { ScriptEntry = new LevelScriptEntry { AmbientSound = -1 } }));
		Check("SourceMissing", RefusalKind.NotPossible, levels.ImportAsync(id, new LevelImport(Path.Combine(_parts.Workspace.Root, "none.prj2"))));
		Check("NoSuchPosition", RefusalKind.NotPossible, levels.MoveAsync(id, FolderOf(session, "Moss Garden"), 3));
		Check("NoSuchLevel", RefusalKind.NotPossible, levels.MoveAsync(id, session.Root, 0));
		Check("NoSuchLevel", RefusalKind.NotPossible, levels.DeleteAsync(id, session.Session.Project.LevelsDirectory));
		Check("FileNotInLevel", RefusalKind.NotPossible, levels.ChooseFileAsync(id, FolderOf(session, "Moss Garden"), "other.prj2"));
		Check("NameInUse", RefusalKind.NotPossible, levels.RenameAsync(id, FolderOf(session, "Moss Garden"), new LevelRename("Salt Cellar") { KeepsFolder = true }));
		_ = Assert.ThrowsException<ArgumentException>(() => { _ = levels.ImportAsync(id, new LevelImport("level.prj2")); });

		File.SetAttributes(session.ProjectFile, FileAttributes.ReadOnly);

		try
		{
			Check("ProjectFileReadOnly", RefusalKind.NotPossible, levels.CreateAsync(id, new NewLevel("Mill")));
			Check("ProjectFileReadOnly", RefusalKind.NotPossible, levels.DeleteAsync(id, FolderOf(session, "Moss Garden")));
			Check("ProjectFileReadOnly", RefusalKind.NotPossible, levels.RenameAsync(id, FolderOf(session, "Moss Garden"), new LevelRename("Fern Garden")));
		}
		finally
		{
			File.SetAttributes(session.ProjectFile, FileAttributes.Normal);
		}

		Assert.AreEqual(file, File.ReadAllText(session.ProjectFile));
		CollectionAssert.AreEquivalent(folders, Directory.GetDirectories(session.Session.Project.LevelsDirectory));
		Assert.AreEqual(0, _parts.Prompts.Confirmations.Count + _parts.Prompts.Errors.Count + _parts.Recycler.Recycled.Count);
	});

	[TestMethod]
	[Timeout(120000)]
	public void ALevelIsImportedAsACopyOrWhereItIs() => WpfTestHost.Run(() =>
	{
		ProjectLevels levels = CreateLevels();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string source = Path.Combine(_parts.Workspace.Root, "elsewhere", "Tower.prj2");

		_ = Directory.CreateDirectory(Path.GetDirectoryName(source)!);
		File.Copy(LevelFiles.ResolveMain(session.Session.Project.ListLevels()[0])!, source);

		byte[] before = File.ReadAllBytes(source);
		LevelOutcome copied = WpfTestHost.Await(levels.ImportAsync(id, new LevelImport(source)));

		Assert.AreEqual((OutcomeKind.Done, "Tower", false), (copied.Kind, copied.Level?.Name, copied.Level?.IsOutside), copied.Reason);
		Assert.IsTrue(File.Exists(Path.Combine(session.Session.Project.LevelsDirectory, "Tower", "Tower.prj2")));

		LevelOutcome kept = WpfTestHost.Await(levels.ImportAsync(id, new LevelImport(source) { Name = "Tower There", StaysInPlace = true }));

		Assert.AreEqual((OutcomeKind.Done, Path.GetDirectoryName(source), true), (kept.Kind, kept.Level?.Folder, kept.Level?.IsOutside), kept.Reason);
		CollectionAssert.AreEqual(before, File.ReadAllBytes(source), "Files that stay in place are not written unless it is asked for.");
	});

	[TestMethod]
	[Timeout(120000)]
	public void ARenameTakesTheFolderAndTheScriptsAlong_WhenItCanAndMay() => WpfTestHost.Run(() =>
	{
		ProjectLevels levels = CreateLevels();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string folder = FolderOf(session, "Moss Garden");

		_scripts.Status = new LevelScriptStatus(true, true);

		LevelOutcome renamed = WpfTestHost.Await(levels.RenameAsync(id, folder, new LevelRename("01 Moss Garden")));

		Assert.AreEqual((OutcomeKind.Done, 0), (renamed.Kind, renamed.Warnings.Count), renamed.Reason);
		Assert.AreEqual(Path.Combine(Path.GetDirectoryName(folder)!, "01 Moss Garden"), renamed.Level!.Folder);
		Assert.IsTrue(Directory.Exists(renamed.Level.Folder) && !Directory.Exists(folder));
		CollectionAssert.Contains(_scripts.Calls, "rename Moss Garden 01 Moss Garden");
		Assert.AreEqual(new LevelScriptOutcome(true) { Kind = LevelScriptKind.Lua }, renamed.Scripts);

		_scripts.Calls.Clear();

		LevelOutcome kept = WpfTestHost.Await(levels.RenameAsync(id, renamed.Level.Folder, new LevelRename("Fern") { KeepsFolder = true, KeepsScriptEntry = true }));

		Assert.AreEqual((OutcomeKind.Done, "Fern", renamed.Level.Folder), (kept.Kind, kept.Level!.Name, kept.Level.Folder));
		Assert.IsFalse(_scripts.Calls.Any(static call => call.StartsWith("rename", StringComparison.Ordinal)));
		Assert.IsNull(kept.Scripts);
		Assert.AreEqual(OutcomeKind.Unchanged, WpfTestHost.Await(levels.RenameAsync(id, kept.Level.Folder, new LevelRename("Fern") { KeepsFolder = true })).Kind);

		_scripts.Status = new LevelScriptStatus(false, false);

		LevelOutcome lacking = WpfTestHost.Await(levels.RenameAsync(id, kept.Level.Folder, new LevelRename("Reed") { KeepsFolder = true }));

		StringAssert.Contains(lacking.Warnings.Single(), "ScriptsNotRenamed");
		Assert.AreEqual((false, lacking.Warnings[0]), (lacking.Scripts!.IsChanged, lacking.Scripts.Reason));

		// The scripts have the level, but nowhere that can be changed.
		_scripts.Status = new LevelScriptStatus(true, true);
		_scripts.CanRename = false;

		LevelOutcome noPlace = WpfTestHost.Await(levels.RenameAsync(id, lacking.Level!.Folder, new LevelRename("Moss") { KeepsFolder = true }));

		Assert.AreEqual((OutcomeKind.Done, "Moss", false), (noPlace.Kind, noPlace.Level!.Name, noPlace.Scripts!.IsChanged));
		StringAssert.Contains(noPlace.Scripts.Reason, "ScriptNoPlace(Reed");
		Assert.AreEqual(noPlace.Scripts.Reason, noPlace.Warnings.Single());
	});

	[TestMethod]
	[Timeout(120000)]
	public void TheFolderOfALevelOutsideOfTheProjectIsNeitherRenamedNorDeleted() => WpfTestHost.Run(() =>
	{
		ProjectLevels levels = CreateLevels();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string folder = FolderOf(session, "Harbor Vault");

		LevelOutcome renamed = WpfTestHost.Await(levels.RenameAsync(id, folder, new LevelRename("Harbor") { KeepsScriptEntry = true }));

		Assert.AreEqual((OutcomeKind.Done, folder, "Harbor", true), (renamed.Kind, renamed.Level!.Folder, renamed.Level.Name, renamed.Level.IsOutside), renamed.Reason);

		LevelOutcome deleted = WpfTestHost.Await(levels.DeleteAsync(id, folder));

		Assert.AreEqual(OutcomeKind.Done, deleted.Kind, deleted.Reason);
		StringAssert.Contains(_parts.Prompts.Confirmations.Single(), "Delete.List");
		Assert.IsTrue(Directory.Exists(folder));
		Assert.IsFalse(deleted.IsRecycled);
		Assert.AreEqual(0, _parts.Recycler.Recycled.Count);
		Assert.AreEqual("Moss Garden, Salt Cellar", Names(session));
	});

	[TestMethod]
	[Timeout(120000)]
	public void AFolderThatAnotherLevelIsInTooIsNeitherRenamedNorDeleted() => WpfTestHost.Run(() =>
	{
		ProjectLevels levels = CreateLevels();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string folder = FolderOf(session, "Moss Garden");

		_ = Directory.CreateDirectory(Path.Combine(folder, "Inside"));
		_ = WpfTestHost.Await(session.Session.UpdateDocumentAsync(static document => document with { Levels = [.. document.Levels, new LevelEntry("Pepper", "Levels/Moss Garden/Inside", null)] }));

		Check("FolderShared", RefusalKind.NotPossible, levels.RenameAsync(id, folder, new LevelRename("Fern")));

		LevelOutcome deleted = WpfTestHost.Await(levels.DeleteAsync(id, folder));

		Assert.AreEqual(OutcomeKind.Done, deleted.Kind, deleted.Reason);
		StringAssert.Contains(_parts.Prompts.Confirmations.Single(), "Delete.Shared");
		StringAssert.Contains(_parts.Prompts.Confirmations.Single(), "Delete.ComesBack");
		Assert.AreEqual(2, deleted.Warnings.Count);
		StringAssert.Contains(deleted.Warnings[0], "FolderShared");
		StringAssert.Contains(deleted.Warnings[1], "Delete.ComesBack");
		Assert.IsTrue(Directory.Exists(Path.Combine(folder, "Inside")));
		Assert.AreEqual("Salt Cellar, Harbor Vault, Pepper", Names(session));

		// The folder of a listed level is taken, also while it is missing.
		string source = Path.Combine(_parts.Workspace.Root, "Source.prj2");

		File.Copy(LevelFiles.ResolveMain(session.Session.Project.ListLevels().Single(static level => level.Name == "Salt Cellar"))!, source);
		Directory.Delete(folder, recursive: true);
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(levels.RenameAsync(id, FolderOf(session, "Harbor Vault"), new LevelRename("Harbor"))).Kind);
		_ = WpfTestHost.Await(session.Session.UpdateDocumentAsync(static document => document with { Levels = [.. document.Levels, new LevelEntry("Lost", "Levels/Fern", null)] }));
		Check("AlreadyListed", RefusalKind.NotPossible, levels.RenameAsync(id, FolderOf(session, "Salt Cellar"), new LevelRename("Fern")));
		Check("AlreadyListed", RefusalKind.NotPossible, levels.CreateAsync(id, new NewLevel("Fern")));
		Check("AlreadyListed", RefusalKind.NotPossible, levels.ImportAsync(id, new LevelImport(source) { Name = "Fern" }));
		Assert.IsFalse(Directory.Exists(Path.Combine(session.Session.Project.LevelsDirectory, "Fern")));
	});

	[TestMethod]
	[Timeout(120000)]
	public void TheOtherLevelOfAFolderIsNotTakenForTheOneThatTheQuestionNamed() => WpfTestHost.Run(() =>
	{
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string folder = FolderOf(session, "Moss Garden");

		_ = WpfTestHost.Await(session.Session.UpdateDocumentAsync(static document => document with { Levels = [.. document.Levels, new LevelEntry("Pepper", "Levels/Moss Garden", null)] }));

		// The named level leaves the list before the answer, so the other one has the folder alone.
		_parts.Prompts.WhenAsked = () => WpfTestHost.Await(session.Session.UpdateDocumentAsync(static document => document with { Levels = [.. document.Levels.Skip(1)] }));

		Check("NotListed", RefusalKind.NotPossible, CreateLevels().DeleteAsync(id, folder));
		StringAssert.Contains(_parts.Prompts.Confirmations.Single(), "Moss Garden");
		Assert.IsTrue(Directory.Exists(folder));
		Assert.AreEqual(0, _parts.Recycler.Recycled.Count);
		Assert.AreEqual("Salt Cellar, Harbor Vault, Pepper", Names(session));
	});

	[TestMethod]
	[Timeout(120000)]
	public void AFolderThatComesBackDuringTheQuestionAboutTheListStays() => WpfTestHost.Run(() =>
	{
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string folder = FolderOf(session, "Moss Garden");
		string away = Path.Combine(_parts.Workspace.Root, "Away");

		Directory.Move(folder, away);
		_parts.Prompts.WhenAsked = () => Directory.Move(away, folder);

		LevelOutcome deleted = WpfTestHost.Await(CreateLevels().DeleteAsync(id, folder));

		Assert.AreEqual(OutcomeKind.Done, deleted.Kind, deleted.Reason);
		StringAssert.Contains(_parts.Prompts.Confirmations.Single(), "Delete.List");
		Assert.IsTrue(Directory.Exists(folder));
		Assert.AreEqual(0, _parts.Recycler.Recycled.Count);
		Assert.AreEqual("Salt Cellar, Harbor Vault", Names(session));
	});

	[TestMethod]
	[Timeout(120000)]
	public void ADeletedLevelGoesIntoTheRecycleBin_AfterTheUserAgreed() => WpfTestHost.Run(() =>
	{
		ProjectLevels levels = CreateLevels();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string folder = FolderOf(session, "Moss Garden");

		_ = Open("Second", out _);
		_parts.Prompts.ConfirmAnswer = false;
		Check("Levels.Kept", RefusalKind.Declined, levels.DeleteAsync(id, folder));
		Assert.AreSame(session, _parts.Shell.ActiveSession, "The user sees the project that the question is about.");
		Assert.IsTrue(Directory.Exists(folder));

		_parts.Prompts.ConfirmAnswer = true;

		LevelOutcome deleted = WpfTestHost.Await(levels.DeleteAsync(id, folder + Path.DirectorySeparatorChar));

		Assert.AreEqual((OutcomeKind.Done, "Moss Garden", false, true), (deleted.Kind, deleted.Level!.Name, deleted.Level.IsMissing, deleted.IsRecycled));
		CollectionAssert.AreEqual(new[] { folder }, _parts.Recycler.Recycled);
		Assert.AreEqual(2, _parts.Prompts.Confirmations.Count(static question => question.Contains("Delete.Folder", StringComparison.Ordinal)));
		Assert.AreEqual("Salt Cellar, Harbor Vault", Names(session));
	});

	[TestMethod]
	[Timeout(120000)]
	public void AFailureSaysWhatIsLeft() => WpfTestHost.Run(() =>
	{
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string folder = FolderOf(session, "Moss Garden");

		_parts.Recycler.Fail = true;

		Task<LevelOutcome> locked = CreateLevels().DeleteAsync(id, folder);

		Check("FolderLocked", RefusalKind.Failed, locked);
		Assert.IsFalse(locked.Result.IsRecycled);
		Assert.IsTrue(Directory.Exists(folder));
		StringAssert.StartsWith(Names(session), "Moss Garden");

		Task<LevelOutcome> half = CreateLevels(new LevelListService(new BreakingRecycler(session.ProjectFile), _parts.Documents)).DeleteAsync(id, folder);

		Check("LeftRecycled", RefusalKind.Failed, half);
		Assert.IsTrue(half.Result.IsRecycled, "The folder is gone although the level is still in the list.");
		StringAssert.StartsWith(Names(session), "Moss Garden");

		string other = FolderOf(session, "Salt Cellar");

		Directory.Delete(session.ProjectFile);
		File.WriteAllText(session.ProjectFile, string.Empty);
		Check("LeftMoved", RefusalKind.Failed, CreateLevels(renamer: new BreakingRenamer()).RenameAsync(id, other, new LevelRename("Pepper")));
		Assert.IsFalse(session.HasOperation);
	});

	[TestMethod]
	[Timeout(120000)]
	public void ALevelThatTombEditorHasOpenKeepsItsFolder() => WpfTestHost.Run(() =>
	{
		ProjectLevels levels = CreateLevels();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string folder = FolderOf(session, "Moss Garden");
		string file = LevelFiles.ResolveMain(session.Session.Project.ListLevels()[0])!;

		using (new Mutex(false, OpenLevelFiles.GetMarkName(file)))
		{
			Check("OpenInEditor", RefusalKind.Busy, levels.DeleteAsync(id, folder));
			Check("OpenInEditor", RefusalKind.Busy, levels.RenameAsync(id, folder, new LevelRename("Fern")));
			Assert.AreEqual(0, _parts.Prompts.Confirmations.Count);
			Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(levels.RenameAsync(id, folder, new LevelRename("Fern") { KeepsFolder = true })).Kind, "The name alone does not touch the file.");
		}

		// A file in a folder of the level goes with it.
		string older = Path.Combine(folder, "Older", "Older.prj2");

		_ = Directory.CreateDirectory(Path.GetDirectoryName(older)!);
		File.Copy(file, older);

		using (new Mutex(false, OpenLevelFiles.GetMarkName(older)))
		{
			Check("OpenInEditor", RefusalKind.Busy, levels.DeleteAsync(id, folder));
			Check("OpenInEditor", RefusalKind.Busy, levels.RenameAsync(id, folder, new LevelRename("Moss")));
		}

		// Nobody knows what is open in a folder that cannot be read.
		var opening = new ProjectOpening(_parts.Shell, _parts.Text) { ListLevelFiles = static (_, _, _) => throw new UnauthorizedAccessException("No luck.") };

		Check("FolderUnreadable", RefusalKind.Failed, CreateLevels(opening: opening).DeleteAsync(id, folder));
		Assert.AreEqual(0, _parts.Prompts.Confirmations.Count);

		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(levels.DeleteAsync(id, folder)).Kind);
	});

	[TestMethod]
	[Timeout(120000)]
	public void NothingIsChangedWhileTheProjectIsBusy() => WpfTestHost.Run(() =>
	{
		ProjectLevels levels = CreateLevels();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string folder = FolderOf(session, "Moss Garden");
		string before = Names(session);

		using (session.BeginOperation("Publish"))
		{
			Check("Busy.Message", RefusalKind.Busy, levels.CreateAsync(id, new NewLevel("Mill")));
			Check("Busy.Message", RefusalKind.Busy, levels.AddScriptEntryAsync(id, folder, new LevelScriptEntry()));
		}

		_parts.Builder.Gate = new TaskCompletionSource();

		LevelManagerPageViewModel page = session.PageOf<LevelManagerPageViewModel>(Presentation.Shell.Pages.ShellPageIds.Levels);

		WpfTestHost.Await(page.List.ReloadFromAsync(session.Session.Project));

		Task build = page.Build.BuildLevelsAsync([folder]);

		WpfTestHost.WaitUntil(() => _parts.Builder.Requests.Count > 0, "the build");
		Check("Extensions.Building", RefusalKind.Busy, levels.DeleteAsync(id, folder));
		Check("Extensions.Building", RefusalKind.Busy, levels.MoveAsync(id, folder, 1));
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(levels.AddScriptEntryAsync(id, folder, new LevelScriptEntry())).Kind, "The scripts are no part of the build of a level.");
		_parts.Builder.Gate.SetResult();
		WpfTestHost.Await(build);

		Assert.AreEqual(before, Names(session));
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(levels.MoveAsync(id, folder, 1)).Kind);
		Assert.AreEqual("Salt Cellar, Moss Garden, Harbor Vault", Names(session));
		Assert.AreEqual(OutcomeKind.Unchanged, WpfTestHost.Await(levels.MoveAsync(id, folder, 1)).Kind);
	});

	[TestMethod]
	[Timeout(120000)]
	public void TwoExtensionsTakeTurns_AndACanceledCallChangesNothing() => WpfTestHost.Run(() =>
	{
		ProjectLevels levels = CreateLevels();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string before = Names(session);

		_ = Assert.ThrowsException<OperationCanceledException>(() => WpfTestHost.Await(levels.CreateAsync(id, new NewLevel("Mill"), new CancellationToken(canceled: true))));
		Assert.AreEqual(before, Names(session));

		Task<LevelOutcome> first = levels.CreateAsync(id, new NewLevel("Mill"));

		Check("Busy.Message", RefusalKind.Busy, levels.CreateAsync(id, new NewLevel("Barn")));
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(first).Kind);
		Assert.AreEqual(before + ", Mill", Names(session));

		Assert.IsTrue(WpfTestHost.Await(_parts.Shell.CloseSessionAsync(session)));
		Check("NotOpen", RefusalKind.NothingOpen, levels.CreateAsync(id, new NewLevel("Barn")));
	});

	[TestMethod]
	[Timeout(120000)]
	[DataRow(false)]
	[DataRow(true)]
	public void AnImportThatFailsAfterItChangedTheFilesOfTheUserNamesThem(bool cancels) => WpfTestHost.Run(() =>
	{
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string source = Path.Combine(_parts.Workspace.Root, "elsewhere", "Tower.prj2");
		string before = Names(session);
		CancellationTokenSource? cancel = null;

		var levels = CreateLevels(importer: new LevelImporter(new BreakingWriter(_parts.Documents, () =>
		{
			if (!cancels)
				throw new IOException("No luck.");

			cancel!.Cancel();
		})));

		_ = Directory.CreateDirectory(Path.GetDirectoryName(source)!);
		Prj2Writer.SaveToPrj2(source, Level.CreateSimpleLevel(TRVersion.Game.TombEngine));

		byte[] bytes = File.ReadAllBytes(source);

		using (cancel = new CancellationTokenSource())
			Check(source, RefusalKind.Failed, levels.ImportAsync(id, new LevelImport(source) { StaysInPlace = true, ChangesFilesInPlace = true, DataFileName = "other" }, cancel.Token));

		CollectionAssert.AreNotEqual(bytes, File.ReadAllBytes(source));
		Assert.AreEqual(before, Names(session));

		// The file has the settings now, so nothing is written and nothing is left.
		using (cancel = new CancellationTokenSource())
		{
			Task<LevelOutcome> again = levels.ImportAsync(id, new LevelImport(source) { StaysInPlace = true, ChangesFilesInPlace = true, DataFileName = "other" }, cancel.Token);

			if (cancels)
				_ = Assert.ThrowsException<TaskCanceledException>(() => WpfTestHost.Await(again));
			else
				Assert.IsFalse(WpfTestHost.Await(again).Reason!.Contains("LeftChanged", StringComparison.Ordinal));
		}
	});

	[TestMethod]
	[Timeout(120000)]
	public void TheFileOfALevelIsChosenAndGivenBack() => WpfTestHost.Run(() =>
	{
		ProjectLevels levels = CreateLevels();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string folder = FolderOf(session, "Salt Cellar");
		string file = Path.Combine(folder, "Variant.prj2");

		File.Copy(LevelFiles.ResolveMain(session.Session.Project.ListLevels()[1])!, file);
		_ = WpfTestHost.Await(levels.ChooseFileAsync(id, folder, null));

		LevelOutcome chosen = WpfTestHost.Await(levels.ChooseFileAsync(id, folder, file));

		Assert.AreEqual((OutcomeKind.Done, "Variant.prj2", file), (chosen.Kind, chosen.Level!.ChosenFile, chosen.Level.FileName));
		Assert.AreEqual(OutcomeKind.Unchanged, WpfTestHost.Await(levels.ChooseFileAsync(id, folder, "variant.prj2")).Kind);
		Assert.IsNull(WpfTestHost.Await(levels.ChooseFileAsync(id, folder, null)).Level!.ChosenFile);
	});

	[TestMethod]
	[Timeout(120000)]
	public void TheScriptEntryIsReadAddedAndRemoved() => WpfTestHost.Run(() =>
	{
		ProjectLevels levels = CreateLevels();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string folder = FolderOf(session, "Salt Cellar");

		LevelScriptState none = WpfTestHost.Await(levels.ReadScriptEntryAsync(id, "Salt Cellar"))!;

		Assert.AreEqual((false, false, LevelScriptKind.Lua), (none.HasEntry, none.HasName, none.Kind));
		Assert.AreEqual(new LevelScriptOutcome(false) { Kind = LevelScriptKind.Lua }, WpfTestHost.Await(levels.RemoveScriptEntryAsync(id, "Salt Cellar")).Scripts);

		LevelOutcome added = WpfTestHost.Await(levels.AddScriptEntryAsync(id, folder, new LevelScriptEntry()));

		Assert.AreEqual((OutcomeKind.Done, new LevelScriptOutcome(true) { Kind = LevelScriptKind.Lua }), (added.Kind, added.Scripts));

		_scripts.Status = new LevelScriptStatus(false, false);
		_scripts.RegisteredStatus = new LevelScriptStatus(false, false);

		LevelOutcome half = WpfTestHost.Await(levels.AddScriptEntryAsync(id, folder, new LevelScriptEntry()));

		Assert.AreEqual((OutcomeKind.Done, true), (half.Kind, half.Scripts!.IsChanged));
		StringAssert.Contains(half.Warnings.Single(), "ScriptIncomplete");
		Assert.AreEqual(half.Warnings[0], half.Scripts.Reason);

		_scripts.CanRegister = false;
		Check("ScriptNoPlace", RefusalKind.NotPossible, levels.AddScriptEntryAsync(id, folder, new LevelScriptEntry()));
		_scripts.CanRegister = true;

		_scripts.Status = new LevelScriptStatus(true, true);
		Assert.AreEqual(OutcomeKind.Unchanged, WpfTestHost.Await(levels.AddScriptEntryAsync(id, folder, new LevelScriptEntry())).Kind);
		Check("ScriptNotRemovable", RefusalKind.NotPossible, levels.RemoveScriptEntryAsync(id, "Salt Cellar"));

		_scripts.RemovalStatus = new LevelScriptStatus(false, true);

		LevelOutcome left = WpfTestHost.Await(levels.RemoveScriptEntryAsync(id, "Salt Cellar"));

		StringAssert.Contains(left.Warnings.Single(), "ScriptLeft");
		Assert.AreEqual((true, left.Warnings[0]), (left.Scripts!.IsChanged, left.Scripts.Reason));

		_scripts.Status = new LevelScriptStatus(true, false);
		Check("ScriptIncomplete", RefusalKind.NotPossible, levels.AddScriptEntryAsync(id, folder, new LevelScriptEntry()));

		_scripts.Status = new LevelScriptStatus(false, false);
		_scripts.RegisterFailure = new IOException("No luck.");
		Check("ScriptsFailed", RefusalKind.Failed, levels.AddScriptEntryAsync(id, folder, new LevelScriptEntry()));
	});

	[TestMethod]
	[Timeout(120000)]
	public void WhatTombIdeCannotChangeAboutAScriptEntryIsTold() => WpfTestHost.Run(() =>
	{
		ProjectLevels levels = CreateLevels();
		ProjectId id = Open("First", out ProjectSessionViewModel session);

		void Expect(bool hasEntry, bool hasName, string? rename, string? removal)
		{
			_scripts.Status = new LevelScriptStatus(hasEntry, hasName);

			LevelScriptState state = WpfTestHost.Await(Task.Run(() => levels.ReadScriptEntryAsync(id, "Salt Cellar")))!;

			Assert.AreEqual((hasEntry, hasName, rename, removal), (state.HasEntry, state.HasName, NameOf(state.RenameObstacle), NameOf(state.RemovalObstacle)));
		}

		static string? NameOf(string? reason)
			=> reason?.Split('(')[0].Split('.')[^1];

		Expect(false, false, "ScriptNothing", "ScriptNothing");
		Expect(true, true, null, "ScriptNotRemovable");

		_scripts.RemovalStatus = new LevelScriptStatus(false, false);
		Expect(true, true, null, null);

		// The engine keeps the name of a level in its texts, and without it nothing is renamed.
		Expect(true, false, "ScriptIncomplete", null);

		_scripts.CanRename = false;
		Expect(true, true, "ScriptNoPlace", null);

		// What the scripts have is told although the changes cannot be worked out.
		_scripts.CheckFailure = new InvalidOperationException("No luck.");
		Expect(true, true, "ScriptNoPlace", "ScriptNotRemovable");
		Assert.IsFalse(_scripts.Calls.Any(static call => call.StartsWith("re", StringComparison.Ordinal)), "Nothing was changed.");

		using var cancellation = new CancellationTokenSource();

		_scripts.ReadGate = new TaskCompletionSource().Task.WaitAsync(cancellation.Token);

		Task<LevelScriptState?> canceled = levels.ReadScriptEntryAsync(id, "Salt Cellar", cancellation.Token);

		cancellation.Cancel();
		_ = Assert.ThrowsException<TaskCanceledException>(() => WpfTestHost.Await(canceled));

		_scripts.ReadGate = null;
		Assert.IsTrue(WpfTestHost.Await(_parts.Shell.CloseSessionAsync(session)));
		Assert.IsNull(WpfTestHost.Await(levels.ReadScriptEntryAsync(id, "Salt Cellar")));
	});

	[TestMethod]
	[Timeout(120000)]
	public void OneScriptEntryIsChangedAtATime_AndNoneWhileAWindowIsOpen() => WpfTestHost.Run(() =>
	{
		ProjectLevels levels = CreateLevels();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string folder = FolderOf(session, "Salt Cellar");
		Func<Task<LevelOutcome>> add = () => levels.AddScriptEntryAsync(id, folder, new LevelScriptEntry());
		Func<Task<LevelOutcome>> remove = () => levels.RemoveScriptEntryAsync(id, "Salt Cellar");

		ComponentDispatcher.PushModal();

		try
		{
			Check("WindowOpen", RefusalKind.Busy, add());
			Check("WindowOpen", RefusalKind.Busy, remove());
		}
		finally
		{
			ComponentDispatcher.PopModal();
		}

		Assert.AreEqual(0, _scripts.Calls.Count(static call => !call.StartsWith("status", StringComparison.Ordinal)));

		foreach ((Func<Task<LevelOutcome>> change, string call) in new[] { (add, "register Salt Cellar"), (remove, "remove Salt Cellar") })
		{
			var gate = new TaskCompletionSource();

			_scripts.ReadGate = gate.Task;
			_scripts.Calls.Clear();

			Task<LevelOutcome> first = change();

			Check("Busy.Message", RefusalKind.Busy, change());
			gate.SetResult();
			Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(first).Kind);
			Assert.AreEqual(1, _scripts.Calls.Count(made => made == call));
			Assert.IsFalse(session.HasOperation);

			// The scripts have the level now, and give it back when it is removed.
			_scripts.Status = new LevelScriptStatus(true, true);
			_scripts.RemovalStatus = new LevelScriptStatus(false, false);
		}
	});

	// Takes the folder away and then keeps the project file from being written.
	private sealed class BreakingRecycler(string projectFile) : IFolderRecycler
	{
		public void Recycle(string folder)
		{
			Directory.Delete(folder, recursive: true);
			File.Delete(projectFile);
			_ = Directory.CreateDirectory(projectFile);
		}

		public void RecycleFile(string file)
			=> throw new NotSupportedException();
	}

	// Does something else before the project file is written.
	private sealed class BreakingWriter(IProjectDocumentWriter inner, Action act) : IProjectDocumentWriter
	{
		public event EventHandler<ProjectDocumentChangedEventArgs>? DocumentChanged
		{
			add => inner.DocumentChanged += value;
			remove => inner.DocumentChanged -= value;
		}

		public Task<ProjectDocument> UpdateAsync(Project project, Func<ProjectDocument, ProjectDocument> change, CancellationToken cancellationToken = default)
			=> UpdateAsync(() => project, change, cancellationToken);

		public Task<ProjectDocument> UpdateAsync(Func<Project> currentProject, Func<ProjectDocument, ProjectDocument> change, CancellationToken cancellationToken = default)
		{
			act();

			return inner.UpdateAsync(currentProject, change, cancellationToken);
		}

		public Task<ProjectDiskCheck> CheckDiskAsync(Project project, CancellationToken cancellationToken = default)
			=> inner.CheckDiskAsync(project, cancellationToken);

		public Task<ProjectDiskCheck> CheckDiskAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
			=> inner.CheckDiskAsync(currentProject, cancellationToken);

		public Task<T> RunExclusiveAsync<T>(Project project, Func<Project, Task<T>> operation, CancellationToken cancellationToken = default)
			=> inner.RunExclusiveAsync(project, operation, cancellationToken);
	}

	// Moves the folder and cannot move it back.
	private sealed class BreakingRenamer : ILevelRenamer
	{
		public Task<LevelRenameResult> RenameAsync(Project project, ProjectLevel level, LevelRenameRequest request, CancellationToken cancellationToken = default)
			=> RenameAsync(() => project, level, request, cancellationToken);

		public Task<LevelRenameResult> RenameAsync(Func<Project> currentProject, ProjectLevel level, LevelRenameRequest request, CancellationToken cancellationToken = default)
		{
			Directory.Move(level.Directory, Path.Combine(Path.GetDirectoryName(level.Directory)!, request.NewName));

			throw new LevelOperationException(LevelProblem.Failed, level.Directory, "No luck.");
		}
	}
}
