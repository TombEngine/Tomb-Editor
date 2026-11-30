using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Projects;
using TombIDE.Core.Sessions;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// What the slot store keeps safe (plan step 8.2b, the rules of section 2): every write follows a rename of the project, nothing is written through a link that leads out of the engine
/// folder, a script that cannot be changed takes its files back, and what is removed goes to the recycle bin.
/// </summary>
[TestClass]
public class ImageSlotStoreSafetyTests : ImageSlotStoreTestBase
{
	private ProjectSessionManager _manager = null!;

	[TestInitialize]
	public void CreateManager()
		=> _manager = new ProjectSessionManager(new ProjectOpener(EngineCatalog.BuiltIn), new ProjectLockService(), new ProjectDocumentWriter(EngineCatalog.BuiltIn));

	[TestCleanup]
	public void DisposeManager()
		=> _manager.DisposeAsync().AsTask().GetAwaiter().GetResult();

	private async Task<ProjectSession> OpenAsync(string engine, string name)
	{
		FixtureProject fixture = Game.CreateFixture(engine, name);
		SessionOpenResult opened = await _manager.OpenAsync(fixture.TrprojPath);

		return opened.Session ?? throw new AssertFailedException("The project did not open: " + opened.Status);
	}

	[TestMethod]
	public async Task AWriteThatLookedAtTheProjectBeforeARenameOfItsFolderGoesToTheRenamedFolder()
	{
		ProjectSession session = await OpenAsync(EngineIds.Trng, "Before Rename");
		Project stale = session.Project;
		string oldRoot = stale.Root;

		_ = await session.RenameAsync(new ProjectRenamer(), "After Rename", renameFolder: true);

		string newRoot = session.Project.Root;
		ImageChange change = await Store.UseBlankAsync(() => session.Project, Slot(stale, "loading-screen"));

		Assert.AreNotEqual(oldRoot, newRoot);
		Assert.IsFalse(Directory.Exists(oldRoot), "The write did not bring the old folder back.");
		Assert.AreEqual(ImageSlotStatus.Blank, (await ReadAsync(session.Project, "loading-screen")).Status);
		Assert.IsTrue(File.Exists(Path.Combine(newRoot, "Engine", "load.bmp")));

		await change.Undo.UndoAsync(() => session.Project, Scripts);

		Assert.AreEqual(ImageSlotStatus.Default, (await ReadAsync(session.Project, "loading-screen")).Status);
	}

	[TestMethod]
	public async Task AnUndoAfterARenameOfTheProjectFolderRestoresTheFilesWhereTheyAreNow()
	{
		ProjectSession session = await OpenAsync(EngineIds.Tr1x, "Before Rename");
		ImageChange change = await Store.UseAsync(
			() => session.Project,
			Slot(session.Project, "legal-screen"),
			(await Store.CheckAsync(() => session.Project, Slot(session.Project, "legal-screen"), UserFile("m.png", TestImages.Png(TestImages.Gradient(160, 90))))).ApplyDefaultFixes(),
			Scripts);

		_ = await session.RenameAsync(new ProjectRenamer(), "After Rename", renameFolder: true);

		await change.Undo.UndoAsync(() => session.Project, Scripts);

		ImageSlotState state = await ReadAsync(session.Project, "legal-screen");

		Assert.AreEqual(ImageSlotStatus.Default, state.Status);
		Assert.AreEqual("legal.webp", state.ReferenceName);
		Assert.IsFalse(File.Exists(Path.Combine(session.Project.EngineRoot, "data", "images", "legal.png")));
	}

	[TestMethod]
	public async Task AResetAndAVersionAndARemovalFollowARenameToo()
	{
		ProjectSession session = await OpenAsync(EngineIds.Tr1x, "Before Rename");
		Project stale = session.Project;
		ImageSlot slot = Slot(stale, "legal-screen");

		_ = await session.RenameAsync(new ProjectRenamer(), "After Rename", renameFolder: true);

		ImageCandidate candidate = await Store.CheckVersionAsync(() => session.Project, slot, ScreenShape.FourByThree, UserFile("v.webp", TestImages.Webp(TestImages.Gradient(120, 90))));

		_ = await Store.AddVersionAsync(() => session.Project, slot, ScreenShape.FourByThree, candidate, Scripts);
		_ = await Store.ResetAsync(() => session.Project, slot, Scripts);
		_ = await Store.RemoveVersionAsync(() => session.Project, slot, ScreenShape.FourByThree);

		Assert.IsFalse(Directory.Exists(stale.Root));
		Assert.AreEqual(1, Recycler.Recycled.Count);
		Assert.IsTrue(Recycler.Recycled[0].StartsWith(session.Project.Root, StringComparison.OrdinalIgnoreCase));
	}

	[TestMethod]
	public async Task TheLooksAtTheVersionsAreKeptForAFewFilesAndNotForEverySaveForAsLongAsTheProgramRuns()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		string version = GameWorkspace.Engine(project, "data/images/4x3/legal.webp");

		_ = Directory.CreateDirectory(Path.GetDirectoryName(version)!);

		File.WriteAllBytes(version, TestImages.Webp(TestImages.Gradient(120, 90)));

		DateTime start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

		// A picture that is saved again has another time, so another key: each of 300 saves would add an entry.
		for (int save = 0; save < 300; save++)
		{
			File.SetLastWriteTimeUtc(version, start.AddSeconds(save));

			Assert.AreEqual(1, (await ReadAsync(project, "legal-screen")).Versions.Count);
		}

		Assert.IsTrue(Store.CachedInfoCount is > 0 and <= 128, "The cache holds " + Store.CachedInfoCount + " entries.");
	}

	[TestMethod]
	public async Task NothingIsWrittenThroughALinkThatLeadsOutOfTheEngineFolder()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		string outside = Path.Combine(Game.Workspace.Root, "elsewhere");
		string images = GameWorkspace.Engine(project, "data/images");

		_ = Directory.CreateDirectory(outside);

		foreach (string file in Directory.GetFiles(images))
			File.Move(file, Path.Combine(outside, Path.GetFileName(file)));

		Directory.Delete(images);

		if (!Junctions.TryCreate(images, outside))
			Assert.Inconclusive("This machine cannot make a junction.");

		string[] before = Scenarios.Snapshot(outside);
		ImageSlot slot = Slot(project, "legal-screen");
		ImageCandidate candidate = await Store.CheckAsync(() => project, slot, UserFile("m.png", TestImages.Png(TestImages.Gradient(160, 90))));

		// The picture can be read through the link, but nothing is written to it.
		Assert.AreEqual(ImageSlotStatus.Default, (await ReadAsync(project, "legal-screen")).Status);

		ImageSlotException error = await Assert.ThrowsExceptionAsync<ImageSlotException>(() => Store.UseAsync(() => project, slot, candidate, Scripts));

		Assert.AreEqual(ImageSlotProblem.WriteFailed, error.Problem);
		CollectionAssert.AreEqual(before, Scenarios.Snapshot(outside));
		Assert.AreEqual("legal.webp", (await ReadAsync(project, "legal-screen")).ReferenceName, "The script is as it was.");
	}

	[TestMethod]
	public async Task AVersionIsNotRemovedThroughALinkEither()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		ImageSlot slot = Slot(project, "legal-screen");
		string images = GameWorkspace.Engine(project, "data/images");
		string outside = Path.Combine(Game.Workspace.Root, "elsewhere");

		_ = Directory.CreateDirectory(Path.Combine(outside, "4x3"));
		File.WriteAllBytes(Path.Combine(outside, "4x3", "legal.webp"), TestImages.Webp(TestImages.Gradient(120, 90)));

		if (!Junctions.TryCreate(Path.Combine(images, "4x3"), Path.Combine(outside, "4x3")))
			Assert.Inconclusive("This machine cannot make a junction.");

		ImageSlotState state = await ReadAsync(project, "legal-screen");

		Assert.AreEqual(0, state.Versions.Count, "A folder that is a link is not listed: it leads out of the engine folder.");
		Assert.IsNull(await Store.RemoveVersionAsync(() => project, slot, ScreenShape.FourByThree));
		Assert.IsTrue(File.Exists(Path.Combine(outside, "4x3", "legal.webp")));
		Assert.AreEqual(0, Recycler.Recycled.Count);
	}

	[TestMethod]
	public async Task AScriptThatCannotBeChangedTakesTheWrittenFilesBack()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		string[] before = Scenarios.Snapshot(project.EngineRoot);

		Scripts = new FailingScripts(returns: false);

		ImageSlotException error = await Assert.ThrowsExceptionAsync<ImageSlotException>(() => UseAsync(project, "legal-screen", "m.png", TestImages.Png(TestImages.Gradient(160, 90))));

		Assert.AreEqual(ImageSlotProblem.ScriptNotChanged, error.Problem);
		CollectionAssert.AreEqual(before, Scenarios.Snapshot(project.EngineRoot));

		Scripts = new FailingScripts(throws: new IOException("The file is in use."));

		error = await Assert.ThrowsExceptionAsync<ImageSlotException>(() => UseAsync(project, "legal-screen", "m.png", TestImages.Png(TestImages.Gradient(160, 90))));

		Assert.AreEqual(ImageSlotProblem.ScriptNotChanged, error.Problem);
		CollectionAssert.AreEqual(before, Scenarios.Snapshot(project.EngineRoot));
	}

	[TestMethod]
	public async Task AChangeOfTheNameInAScriptThatIsOpenWithUnsavedChangesIsRefusedAndTheFilesAreAsTheyWere()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		string[] before = Scenarios.Contents(project.EngineRoot);
		var studio = new UnsavedScripts(Scripts, "gameflow.json5");

		Scripts = studio;

		// A picture of another type than the name says would change the name in the script, which is open with changes that are not saved.
		ImageSlotException error = await Assert.ThrowsExceptionAsync<ImageSlotException>(() => UseAsync(project, "legal-screen", "m.png", TestImages.Png(TestImages.Gradient(160, 90))));

		Assert.AreEqual(ImageSlotProblem.ScriptUnsaved, error.Problem);
		Assert.AreEqual("gameflow.json5", error.Detail, "The text says which script to save or close.");
		Assert.AreEqual(0, studio.Changes, "The script was not asked to change.");
		CollectionAssert.AreEqual(before, Scenarios.Contents(project.EngineRoot), "The picture that was written is taken back: the files are as they were.");

		// Saved or closed, the change is made.
		studio.Unsaved.Clear();

		ImageChange change = await UseAsync(project, "legal-screen", "m.png", TestImages.Png(TestImages.Gradient(160, 90)));

		Assert.AreEqual(1, studio.Changes);

		// A reset that puts the name of the package back is a change of the name too.
		string[] used = Scenarios.Contents(project.EngineRoot);

		studio.Unsaved.Add("gameflow.json5");

		error = await Assert.ThrowsExceptionAsync<ImageSlotException>(() => Store.ResetAsync(() => project, Slot(project, "legal-screen"), Scripts));

		Assert.AreEqual(ImageSlotProblem.ScriptUnsaved, error.Problem);
		CollectionAssert.AreEqual(used, Scenarios.Contents(project.EngineRoot));
		Assert.IsFalse(change.Undo.IsDone);
	}

	[TestMethod]
	public async Task APictureOfTheSameTypeIsUsedWhileTheScriptHasUnsavedChangesSinceTheNameStaysAsItIs()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		var studio = new UnsavedScripts(Scripts, "gameflow.json5");

		Scripts = studio;

		// The picture of the package is a WebP, and so is this one: it is written under the name that the script has, and the script is never edited.
		ImageChange change = await UseAsync(project, "legal-screen", "m.webp", TestImages.Webp(TestImages.Gradient(160, 90)));
		ImageSlotState state = await ReadAsync(project, "legal-screen");

		Assert.AreEqual(ImageChangeKind.PictureUsed, change.Kind);
		Assert.AreEqual(ImageSlotStatus.Custom, state.Status);
		Assert.AreEqual("legal.webp", state.ReferenceName);
		Assert.AreEqual(0, studio.Changes, "The script was not asked to change.");

		// A reset of a slot whose script names the picture of the package is the same: the name does not change.
		_ = await Store.ResetAsync(() => project, Slot(project, "legal-screen"), Scripts);

		Assert.AreEqual(ImageSlotStatus.Default, (await ReadAsync(project, "legal-screen")).Status);
		Assert.AreEqual(0, studio.Changes);
	}

	[TestMethod]
	public async Task AnUndoThatWouldEditAScriptWithUnsavedChangesIsRefusedAndNothingIsDone()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		var studio = new UnsavedScripts(Scripts);

		Scripts = studio;

		string[] before = Scenarios.Contents(project.EngineRoot);
		ImageChange change = await UseAsync(project, "legal-screen", "m.png", TestImages.Png(TestImages.Gradient(160, 90)));
		string[] used = Scenarios.Contents(project.EngineRoot);

		// The user types in the script and does not save: the name that goes back would stay in the editor, and the picture of the new name would be gone from the disk.
		studio.Unsaved.Add("gameflow.json5");

		ImageSlotException error = await Assert.ThrowsExceptionAsync<ImageSlotException>(() => Store.UndoAsync(() => project, change, Scripts));

		Assert.AreEqual(ImageSlotProblem.ScriptUnsaved, error.Problem);
		Assert.AreEqual("gameflow.json5", error.Detail);
		Assert.AreEqual(1, studio.Changes, "The script was not asked to change back.");
		Assert.IsFalse(change.Undo.IsDone);
		CollectionAssert.AreEqual(used, Scenarios.Contents(project.EngineRoot), "Nothing was put back.");

		// Saved or closed, the undo is made.
		studio.Unsaved.Clear();

		await Store.UndoAsync(() => project, change, Scripts);

		Assert.IsTrue(change.Undo.IsDone);
		Assert.AreEqual(2, studio.Changes);
		CollectionAssert.AreEqual(before, Scenarios.Contents(project.EngineRoot));
	}

	[TestMethod]
	public async Task ASlotThatNoScriptNamesIsChangedWhateverTheStudioHolds()
	{
		Project project = Game.CreateProject(EngineIds.Trng);

		Scripts = new UnsavedScripts(Scripts, "script.txt", "Script.txt", "gameflow.json5");

		ImageChange change = await UseAsync(project, "loading-screen", "m.bmp", TestImages.Bitmap24(TestImages.Gradient(80, 60)));

		Assert.AreEqual(ImageChangeKind.PictureUsed, change.Kind);
	}

	[TestMethod]
	public async Task AScriptThatIsNotUtf8IsNotChangedWithoutAStudioAndTheWrittenFilesAreTakenBack()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		string gameflow = GameWorkspace.Engine(project, "cfg/tr1/gameflow.json5");

		// A comment with an accent in an ANSI code page: written back as UTF-8 the accent would be a different character.
		File.WriteAllText(gameflow, "// caf" + (char)0xE9 + "\r\n" + File.ReadAllText(gameflow), System.Text.Encoding.Latin1);

		string[] before = Scenarios.Contents(project.EngineRoot);

		ImageSlotException error = await Assert.ThrowsExceptionAsync<ImageSlotException>(() => UseAsync(project, "legal-screen", "m.png", TestImages.Png(TestImages.Gradient(160, 90))));

		Assert.AreEqual(ImageSlotProblem.ScriptEncoding, error.Problem, "The text says that the script is not UTF-8, and not that it names another picture.");
		Assert.AreEqual("gameflow.json5", error.Detail);
		CollectionAssert.AreEqual(before, Scenarios.Contents(project.EngineRoot), "The picture and the script are as they were.");
	}

	[TestMethod]
	public async Task AScriptChangeThatEndsWithAnExceptionTakesTheWrittenFilesBack()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		string[] before = Scenarios.Snapshot(project.EngineRoot);
		byte[] picture = TestImages.Png(TestImages.Gradient(160, 90));

		// The studio stops while the change runs (the project or the application closes): the dispatcher cancels the request.
		Scripts = new FailingScripts(throws: new TaskCanceledException("The dispatcher shut down."));

		_ = await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => UseAsync(project, "legal-screen", "m.png", picture));

		CollectionAssert.AreEqual(before, Scenarios.Snapshot(project.EngineRoot), "A cancelled request leaves the files as they were.");

		// The studio restarts after a folder change: the request meets a studio that was disposed, or a document that cannot take the edit.
		foreach (Exception failure in new Exception[] { new ObjectDisposedException("studio"), new NotSupportedException("The document cannot be edited.") })
		{
			Scripts = new FailingScripts(throws: failure);

			ImageSlotException error = await Assert.ThrowsExceptionAsync<ImageSlotException>(() => UseAsync(project, "legal-screen", "m.png", picture));

			Assert.AreEqual(ImageSlotProblem.ScriptNotChanged, error.Problem, failure.GetType().Name);
			CollectionAssert.AreEqual(before, Scenarios.Snapshot(project.EngineRoot), failure.GetType().Name);
		}

		// What is not expected at all still takes the files back before it goes on to the page.
		Scripts = new FailingScripts(throws: new ArgumentException("Not expected."));

		_ = await Assert.ThrowsExceptionAsync<ArgumentException>(() => UseAsync(project, "legal-screen", "m.png", picture));

		CollectionAssert.AreEqual(before, Scenarios.Snapshot(project.EngineRoot));
	}

	[TestMethod]
	public async Task ThePictureIsNotCancelledOnceItsFilesAreWrittenWhileTheScriptIsChanged()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		ImageSlot slot = Slot(project, "legal-screen");
		var recording = new TokenRecordingScripts(Scripts);
		using var source = new CancellationTokenSource();

		ImageCandidate candidate = await Store.CheckAsync(() => project, slot, UserFile("m.png", TestImages.Png(TestImages.Gradient(160, 90))));

		_ = await Store.UseAsync(() => project, slot, candidate.ApplyDefaultFixes(), recording, source.Token);

		Assert.AreEqual(1, recording.Tokens.Count);
		Assert.IsFalse(recording.Tokens[0].CanBeCanceled, "The change of the script does not take the token of the caller: the files are written already.");
	}

	[TestMethod]
	public async Task AChangeThatWaitsForItsTurnAsksForTheProjectOnlyWhenItHasIt()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		ImageSlot slot = Slot(project, "legal-screen");
		var blocking = new BlockingScripts(Scripts);
		ImageCandidate candidate = await Store.CheckAsync(() => project, slot, UserFile("a.png", TestImages.Png(TestImages.Gradient(160, 90))));

		// One change is in its script step and holds the gate; the next one waits behind it.
		Task holding = Store.UseAsync(() => project, slot, candidate.ApplyDefaultFixes(), blocking);

		await blocking.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));

		int asked = 0;
		Task waiting = Store.ResetAsync(
			() =>
			{
				_ = Interlocked.Increment(ref asked);

				return project;
			},
			slot,
			Scripts);

		await Task.Delay(200);

		Assert.AreEqual(0, Volatile.Read(ref asked), "The change that waits has not looked at the project: a rename that came meanwhile is followed because it asks when it has its turn.");

		blocking.Release();

		await holding.WaitAsync(TimeSpan.FromSeconds(10));
		await waiting.WaitAsync(TimeSpan.FromSeconds(10));

		Assert.IsTrue(Volatile.Read(ref asked) >= 1, "It asked when the gate was its own.");
	}

	[TestMethod]
	public async Task AnUndoThatCannotPutAFileBackFailsAndKeepsTheFileForANewTry()
	{
		Project project = Game.CreateProject(EngineIds.Trng);
		string file = GameWorkspace.Engine(project, "load.bmp");
		byte[] original = Bytes(file);
		byte[] picture = TestImages.Bitmap24(TestImages.Gradient(80, 60, blue: 200));
		ImageChange change = await UseAsync(project, "loading-screen", "my.bmp", picture);

		// A program has the picture open and does not let it be replaced.
		using (var held = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			ImageSlotException error = await Assert.ThrowsExceptionAsync<ImageSlotException>(() => Store.UndoAsync(() => project, change, Scripts));

			Assert.AreEqual(ImageSlotProblem.WriteFailed, error.Problem);
			Assert.IsFalse(change.Undo.IsDone, "An undo that did not put the file back is not done.");
		}

		CollectionAssert.AreEqual(picture, Bytes(file));

		await Store.UndoAsync(() => project, change, Scripts);

		Assert.IsTrue(change.Undo.IsDone);
		CollectionAssert.AreEqual(original, Bytes(file), "The file that the first try could not put back is put back by the next.");
	}

	[TestMethod]
	public async Task AnUndoThatChangedTheScriptBackAndCannotRemoveAFileOnlyRemovesTheFileTheNextTime()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		string gameflow = GameWorkspace.Engine(project, "cfg/tr1/gameflow.json5");
		string script = File.ReadAllText(gameflow);
		string made = GameWorkspace.Engine(project, "data/images/legal.png");
		ImageChange change = await UseAsync(project, "legal-screen", "m.png", TestImages.Png(TestImages.Gradient(160, 90)));

		Assert.IsTrue(File.Exists(made), "The picture is written under the name that the script has now.");

		using (var held = new FileStream(made, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			ImageSlotException error = await Assert.ThrowsExceptionAsync<ImageSlotException>(() => Store.UndoAsync(() => project, change, Scripts));

			Assert.AreEqual(ImageSlotProblem.WriteFailed, error.Problem);
		}

		Assert.AreEqual(script, File.ReadAllText(gameflow), "The script went back at the first try.");

		await Store.UndoAsync(() => project, change, Scripts);

		Assert.IsTrue(change.Undo.IsDone, "The second try did not ask the script again, which had its old name already.");
		Assert.IsFalse(File.Exists(made));
		Assert.AreEqual(script, File.ReadAllText(gameflow));
	}

	[TestMethod]
	public async Task AnUndoWaitsForTheChangeThatTheStoreIsWriting()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		ImageSlot slot = Slot(project, "legal-screen");
		ImageChange first = await UseAsync(project, "legal-screen", "a.png", TestImages.Png(TestImages.Gradient(160, 90)));
		var blocking = new BlockingScripts(Scripts);
		ImageCandidate candidate = await Store.CheckAsync(() => project, slot, UserFile("b.webp", TestImages.Webp(TestImages.Gradient(160, 90))));

		// The second change is in its script step, holding the gate.
		Task second = Store.UseAsync(() => project, slot, candidate.ApplyDefaultFixes(), blocking);

		await blocking.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));

		Task undo = Store.UndoAsync(() => project, first, Scripts);

		await Task.Delay(200);

		Assert.IsFalse(undo.IsCompleted, "The undo does not run in the middle of another write of the store.");

		blocking.Release();

		await second;

		await undo.WaitAsync(TimeSpan.FromSeconds(10));

		Assert.IsTrue(first.Undo.IsDone, "It ran when the other change was written.");
	}

	[TestMethod]
	public async Task AnUndoWhoseScriptWasChangedMeanwhileDoesNothingAndSaysSo()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		ImageChange change = await UseAsync(project, "legal-screen", "m.png", TestImages.Png(TestImages.Gradient(160, 90)));
		string gameflow = GameWorkspace.Engine(project, "cfg/tr1/gameflow.json5");

		// Someone named another picture meanwhile.
		File.WriteAllText(gameflow, File.ReadAllText(gameflow).Replace("\"legal.png\"", "\"elsewhere.png\""));

		ImageSlotException error = await Assert.ThrowsExceptionAsync<ImageSlotException>(() => change.Undo.UndoAsync(() => project, Scripts));

		Assert.AreEqual(ImageSlotProblem.ScriptNotChanged, error.Problem);
		Assert.IsFalse(change.Undo.IsDone);
		Assert.IsTrue(File.Exists(GameWorkspace.Engine(project, "data/images/legal.png")), "The files were not touched either.");
	}

	[TestMethod]
	public async Task ACancelledOperationWritesNothing()
	{
		Project project = Game.CreateProject(EngineIds.Trng);
		byte[] before = Bytes(GameWorkspace.Engine(project, "load.bmp"));
		using var cancelled = new CancellationTokenSource();

		await cancelled.CancelAsync();

		await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => Store.UseBlankAsync(() => project, Slot(project, "loading-screen"), cancelled.Token));
		CollectionAssert.AreEqual(before, Bytes(GameWorkspace.Engine(project, "load.bmp")));
	}

	[TestMethod]
	public async Task ChangesThatAreAskedForAtTheSameTimeRunOneAfterTheOther()
	{
		Project project = Game.CreateProject(EngineIds.Trng);
		ImageSlot slot = Slot(project, "loading-screen");

		Task[] tasks = [.. Enumerable.Range(0, 6).Select(index => index % 2 == 0 ? (Task)Store.UseBlankAsync(() => project, slot) : Store.ResetAsync(() => project, slot, Scripts))];

		await Task.WhenAll(tasks);

		ImageSlotState state = await ReadAsync(project, "loading-screen");

		Assert.IsTrue(state.Status is ImageSlotStatus.Blank or ImageSlotStatus.Default, "The file is whole, whichever change was the last.");
		Assert.AreEqual(0, state.Problems.Count);
	}

	[TestMethod]
	public async Task APictureOfASlotWithAFileOfItsOwnIsRemovedToTheRecycleBinAndUndoBringsItBack()
	{
		Project project = Game.CreateProject(EngineIds.Trng);
		var slot = new ImageSlot
		{
			Id = "splash",
			LabelKey = "Game.Splash",
			Locator = new FixedFileLocator("splash.bmp"),
			Rules = new() { NativeExtensions = [".bmp"], AcceptedExtensions = [".bmp"], ConvertTo = ImageConversion.Bitmap24 }
		};
		byte[] splash = TestImages.Bitmap24(TestImages.Gradient(512, 256));

		File.WriteAllBytes(GameWorkspace.Engine(project, "splash.bmp"), splash);

		ImageChange? removed = await Store.RemoveAsync(() => project, slot);

		Assert.IsNotNull(removed);
		Assert.AreEqual(ImageChangeKind.PictureRemoved, removed.Kind);
		Assert.IsFalse(File.Exists(GameWorkspace.Engine(project, "splash.bmp")));
		Assert.AreEqual(GameWorkspace.Engine(project, "splash.bmp"), Recycler.Recycled.Single());
		Assert.IsNull(await Store.RemoveAsync(() => project, slot), "There is nothing to remove now.");
		Assert.AreEqual(ImageSlotStatus.Missing, (await Store.ReadAsync(() => project, slot)).Status);

		await removed.Undo.UndoAsync(() => project, Scripts);

		CollectionAssert.AreEqual(splash, Bytes(GameWorkspace.Engine(project, "splash.bmp")));
	}

	[TestMethod]
	public async Task ARemovalThatTheRecycleBinRefusesLeavesTheFile()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		ImageSlot slot = Slot(project, "legal-screen");

		_ = await Store.AddVersionAsync(() => project, slot, ScreenShape.FourByThree, await Store.CheckVersionAsync(() => project, slot, ScreenShape.FourByThree, UserFile("v.webp", TestImages.Webp(TestImages.Gradient(120, 90)))), Scripts);

		Recycler.Fail = true;

		ImageSlotException error = await Assert.ThrowsExceptionAsync<ImageSlotException>(() => Store.RemoveVersionAsync(() => project, slot, ScreenShape.FourByThree));

		Assert.AreEqual(ImageSlotProblem.WriteFailed, error.Problem);
		Assert.IsTrue(File.Exists(GameWorkspace.Engine(project, "data/images/4x3/legal.webp")), "It is never deleted for good instead.");
	}

	[TestMethod]
	public async Task TheLegacyStructureHasItsPicturesInTheProjectFolder()
	{
		FixtureProject fixture = Game.Workspace.CreateProject(EngineIds.Trng, new FixtureOptions { LegacyStructure = true, WithExternalLevel = false }, "Old Project");

		File.WriteAllBytes(Path.Combine(fixture.Root, "load.bmp"), GameWorkspace.LoadingBitmap);

		Project project = Documents.ProjectOf(fixture);
		ImageSlotState state = await ReadAsync(project, "loading-screen");

		Assert.AreEqual(fixture.Root, project.EngineRoot);
		Assert.AreEqual(Path.Combine(fixture.Root, "load.bmp"), state.PicturePath);
		Assert.AreEqual(ImageSlotStatus.Default, state.Status);
	}

	private sealed class UnsavedScripts(IScriptReferenceChanger inner, params string[] unsaved) : IScriptReferenceChanger
	{
		/// <summary>The names of the scripts that the studio holds with unsaved changes.</summary>
		public HashSet<string> Unsaved { get; } = new(unsaved, StringComparer.OrdinalIgnoreCase);

		/// <summary>How many changes of a name the studio was asked for.</summary>
		public int Changes { get; private set; }

		public Task<bool> HasUnsavedChangesAsync(string file, CancellationToken cancellationToken = default)
			=> Task.FromResult(Unsaved.Contains(Path.GetFileName(file)));

		public Task<bool> ChangeAsync(ScriptReferenceChange change, CancellationToken cancellationToken = default)
		{
			Changes++;

			return inner.ChangeAsync(change, cancellationToken);
		}
	}

	private sealed class BlockingScripts(IScriptReferenceChanger inner) : IScriptReferenceChanger
	{
		private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

		/// <summary>Completes when a change of a script has started and waits.</summary>
		public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public void Release()
			=> _release.SetResult();

		public async Task<bool> ChangeAsync(ScriptReferenceChange change, CancellationToken cancellationToken = default)
		{
			Entered.TrySetResult();

			await _release.Task;

			return await inner.ChangeAsync(change, cancellationToken);
		}
	}

	private sealed class TokenRecordingScripts(IScriptReferenceChanger inner) : IScriptReferenceChanger
	{
		public List<CancellationToken> Tokens { get; } = [];

		public Task<bool> ChangeAsync(ScriptReferenceChange change, CancellationToken cancellationToken = default)
		{
			Tokens.Add(cancellationToken);

			return inner.ChangeAsync(change, cancellationToken);
		}
	}

	private sealed class FailingScripts(bool returns = true, Exception? throws = null) : IScriptReferenceChanger
	{
		public Task<bool> ChangeAsync(ScriptReferenceChange change, CancellationToken cancellationToken = default)
			=> throws is not null ? Task.FromException<bool>(throws) : Task.FromResult(returns);
	}
}
