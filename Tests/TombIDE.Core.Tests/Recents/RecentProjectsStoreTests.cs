using TombIDE.Core.Recents;
using TombLib.Utils;

namespace TombIDE.Core.Tests.Recents;

/// <summary>
/// The list of projects (plan step 4.5, [START-PERSISTENCE]): the file format of the old IDE, the de-duplication by project folder, and the entries that are never dropped.
/// </summary>
[TestClass]
public class RecentProjectsStoreTests
{
	private string _config = null!;
	private string _projects = null!;

	[TestInitialize]
	public void CreateFolders()
	{
		string root = Directory.CreateTempSubdirectory("tide-recents-").FullName;

		_config = Path.Combine(root, "config");
		_projects = Path.Combine(root, "projects");

		_ = Directory.CreateDirectory(_config);
		_ = Directory.CreateDirectory(_projects);
	}

	[TestCleanup]
	public void DeleteFolders()
		=> Directory.Delete(Path.GetDirectoryName(_config)!, recursive: true);

	private RecentProjectsStore CreateStore()
		=> new(_config);

	private string ProjectFile(string folderName, string fileName = "Game.trproj", bool create = true)
	{
		string folder = Path.Combine(_projects, folderName);
		string file = Path.Combine(folder, fileName);

		if (create)
		{
			_ = Directory.CreateDirectory(folder);
			File.WriteAllText(file, "{}");
		}

		return file;
	}

	private static string[] Paths(IReadOnlyList<RecentProject> list)
		=> [.. list.Select(static entry => entry.ProjectFile)];

	[TestMethod]
	public async Task AFolderWithoutAListIsAnEmptyList()
	{
		Assert.AreEqual(0, (await CreateStore().LoadAsync()).Count);
		Assert.IsFalse(File.Exists(Path.Combine(_config, RecentProjectsStore.FileName)), "Reading never creates the file.");
	}

	[TestMethod]
	public async Task AProjectIsAddedToTheEndAndTheListSurvivesANewStore()
	{
		string first = ProjectFile("First");
		string second = ProjectFile("Second");

		RecentProjectsStore store = CreateStore();

		Assert.IsTrue((await store.AddAsync(first)).Added);
		Assert.IsTrue((await store.AddAsync(second)).Added);

		CollectionAssert.AreEqual(new[] { first, second }, Paths(await CreateStore().LoadAsync()));
	}

	[TestMethod]
	public async Task TheFileIsTheListOfStringsThatTheOldIdeWrites()
	{
		string first = ProjectFile("First");

		_ = await CreateStore().AddAsync(first);

		// The old IDE reads and writes the file with the XML utilities of TombLib: what this store writes must be what that code reads.
		List<string> read = XmlUtils.ReadXmlFile<List<string>>(Path.Combine(_config, RecentProjectsStore.FileName));

		CollectionAssert.AreEqual(new[] { first }, read);
	}

	[TestMethod]
	public async Task AFileThatTheOldIdeWroteIsRead()
	{
		string first = ProjectFile("First");
		string second = ProjectFile("Second");

		XmlUtils.WriteXmlFile(Path.Combine(_config, RecentProjectsStore.FileName), new List<string> { first, second });

		CollectionAssert.AreEqual(new[] { first, second }, Paths(await CreateStore().LoadAsync()));
	}

	[TestMethod]
	public async Task AProjectOfAFolderThatIsOnTheListIsSelectedAndNotAddedAgain()
	{
		string first = ProjectFile("First");
		RecentProjectsStore store = CreateStore();

		_ = await store.AddAsync(first);

		// The same folder in another spelling, and another project file in the same folder: the folder tells the project (the rule of the old IDE).
		string upper = first.Replace("First", "FIRST", StringComparison.Ordinal);
		string other = ProjectFile("First", "Other.trproj");

		RecentAddResult sameFolder = await store.AddAsync(upper);
		RecentAddResult otherFile = await store.AddAsync(other);

		Assert.IsFalse(sameFolder.Added);
		Assert.AreEqual(first, sameFolder.Entry.ProjectFile);
		Assert.IsFalse(otherFile.Added);
		Assert.AreEqual(first, otherFile.Entry.ProjectFile);
		CollectionAssert.AreEqual(new[] { first }, Paths(await store.LoadAsync()));
	}

	[TestMethod]
	public async Task TwoEntriesOfOneFolderInTheFileAreOneEntry()
	{
		string first = ProjectFile("First");
		string other = ProjectFile("First", "Other.trproj");
		string second = ProjectFile("Second");

		XmlUtils.WriteXmlFile(Path.Combine(_config, RecentProjectsStore.FileName), new List<string> { first, second, other });

		CollectionAssert.AreEqual(new[] { first, second }, Paths(await CreateStore().LoadAsync()));
	}

	[TestMethod]
	public async Task AnEntryWhoseFileIsGoneStaysOnTheListAndIsMarkedMissing()
	{
		string here = ProjectFile("Here");
		string gone = ProjectFile("Gone", create: false);

		RecentProjectsStore store = CreateStore();

		_ = await store.AddAsync(here);
		_ = await store.AddAsync(gone);

		RecentProject[] list = [.. await CreateStore().LoadAsync()];

		Assert.AreEqual(2, list.Length);
		Assert.IsFalse(list[0].IsMissing());
		Assert.IsTrue(list[1].IsMissing());

		// Loading again, after the list was written, drops nothing: the legacy start page rewrote the file with the valid projects only.
		Assert.AreEqual(2, (await store.LoadAsync()).Count);
	}

	[TestMethod]
	public async Task RemovingAnEntryLeavesTheProjectAndTheOthers()
	{
		string first = ProjectFile("First");
		string second = ProjectFile("Second");
		RecentProjectsStore store = CreateStore();

		_ = await store.AddAsync(first);
		_ = await store.AddAsync(second);

		Assert.IsTrue(await store.RemoveAsync(first));
		Assert.IsFalse(await store.RemoveAsync(first));

		CollectionAssert.AreEqual(new[] { second }, Paths(await store.LoadAsync()));
		Assert.IsTrue(File.Exists(first), "Removing from the list never touches the project.");
	}

	[TestMethod]
	public async Task AnEntryMovesUpAndDownAndStopsAtTheEnds()
	{
		string a = ProjectFile("A");
		string b = ProjectFile("B");
		string c = ProjectFile("C");
		RecentProjectsStore store = CreateStore();

		foreach (string file in new[] { a, b, c })
			_ = await store.AddAsync(file);

		Assert.IsTrue(await store.MoveAsync(c, -1));
		CollectionAssert.AreEqual(new[] { a, c, b }, Paths(await store.LoadAsync()));

		Assert.IsTrue(await store.MoveAsync(c, -10));
		CollectionAssert.AreEqual(new[] { c, a, b }, Paths(await store.LoadAsync()));

		Assert.IsFalse(await store.MoveAsync(c, -1), "The first entry cannot go up.");
		Assert.IsTrue(await store.MoveAsync(c, 1));
		CollectionAssert.AreEqual(new[] { a, c, b }, Paths(await store.LoadAsync()));
		Assert.IsFalse(await store.MoveAsync(ProjectFile("Unlisted"), 1));
	}

	[TestMethod]
	public async Task OpeningAProjectAddsItAndKeepsTheTime()
	{
		string first = ProjectFile("First");
		RecentProjectsStore store = CreateStore();

		DateTime before = DateTime.UtcNow.AddSeconds(-1);
		RecentProject opened = await store.RecordOpenedAsync(first);

		Assert.AreEqual(first, opened.ProjectFile);
		Assert.IsTrue(opened.LastOpenedUtc > before);

		RecentProject[] list = [.. await CreateStore().LoadAsync()];

		Assert.AreEqual(1, list.Length);
		Assert.AreEqual(opened.LastOpenedUtc, list[0].LastOpenedUtc);
	}

	[TestMethod]
	public async Task OpeningARenamedProjectFileRepairsItsEntryInPlace()
	{
		string a = ProjectFile("A", "Old.trproj");
		string b = ProjectFile("B");
		RecentProjectsStore store = CreateStore();

		_ = await store.AddAsync(a);
		_ = await store.AddAsync(b);

		// The migration of a V1 project renames the project file: opening the new file repairs the entry that named the old one.
		string renamed = ProjectFile("A", "New.trproj");

		_ = await store.RecordOpenedAsync(renamed);

		CollectionAssert.AreEqual(new[] { renamed, b }, Paths(await store.LoadAsync()));
	}

	[TestMethod]
	public async Task ReplacingAnEntryKeepsItsPlaceAndItsTime()
	{
		string a = ProjectFile("A");
		string b = ProjectFile("B");
		string moved = ProjectFile("Moved");
		RecentProjectsStore store = CreateStore();

		_ = await store.AddAsync(a);
		_ = await store.AddAsync(b);

		RecentProject opened = await store.RecordOpenedAsync(a);
		RecentProject? replaced = await store.ReplaceAsync(a, moved);

		Assert.IsNotNull(replaced);
		Assert.AreEqual(moved, replaced.ProjectFile);
		Assert.AreEqual(opened.LastOpenedUtc, replaced.LastOpenedUtc);
		CollectionAssert.AreEqual(new[] { moved, b }, Paths(await store.LoadAsync()));
		Assert.IsNull(await store.ReplaceAsync(ProjectFile("Never"), moved));
	}

	[TestMethod]
	public async Task ReplacingAnEntryByAProjectThatIsListedAlreadyOnlyRemovesTheOldEntry()
	{
		string a = ProjectFile("A");
		string b = ProjectFile("B");
		RecentProjectsStore store = CreateStore();

		_ = await store.AddAsync(a);
		_ = await store.AddAsync(b);

		RecentProject? kept = await store.ReplaceAsync(a, b);

		Assert.IsNotNull(kept);
		Assert.AreEqual(b, kept.ProjectFile);
		CollectionAssert.AreEqual(new[] { b }, Paths(await store.LoadAsync()));
	}

	[TestMethod]
	public async Task AListThatCannotBeReadIsKeptAndTheListStartsEmpty()
	{
		string path = Path.Combine(_config, RecentProjectsStore.FileName);

		File.WriteAllText(path, "this is not xml");

		RecentProjectsStore store = CreateStore();

		Assert.AreEqual(0, (await store.LoadAsync()).Count);
		Assert.AreEqual("this is not xml", File.ReadAllText(path + ".corrupt"));

		string first = ProjectFile("First");

		_ = await store.AddAsync(first);

		CollectionAssert.AreEqual(new[] { first }, Paths(await store.LoadAsync()));
	}

	[TestMethod]
	public async Task AListThatIsInUseIsNeitherWrittenOverNorKeptAsCorrupt()
	{
		string first = ProjectFile("First");
		string second = ProjectFile("Second");
		RecentProjectsStore store = CreateStore();

		_ = await store.AddAsync(first);

		string path = Path.Combine(_config, RecentProjectsStore.FileName);
		string before = File.ReadAllText(path);

		// Another program holds the file without sharing it: the list cannot be read for now.
		using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
		{
			Assert.AreEqual(0, (await store.LoadAsync()).Count, "A list that cannot be read now is shown empty.");
			_ = await Assert.ThrowsExceptionAsync<IOException>(() => store.AddAsync(second), "A change is refused rather than written over the entries that could not be read.");
		}

		Assert.AreEqual(before, File.ReadAllText(path));
		Assert.IsFalse(File.Exists(path + ".corrupt"), "A list that is only in use is not damaged.");
		CollectionAssert.AreEqual(new[] { first }, Paths(await store.LoadAsync()));
	}

	[TestMethod]
	public async Task AListThatTheOldIdeIsWritingInPlaceIsInUseAndNotTakenForADamagedOne()
	{
		string first = ProjectFile("First");
		string second = ProjectFile("Second");
		RecentProjectsStore store = CreateStore();

		_ = await store.AddAsync(first);

		string path = Path.Combine(_config, RecentProjectsStore.FileName);

		// The old IDE truncates the list and writes it again with a handle that shares reading only: what is there in between is not a list.
		using (var writer = new FileStream(path, FileMode.Create, FileAccess.Write))
		{
			writer.Write("<?xml"u8);
			writer.Flush();

			Assert.AreEqual(0, (await store.LoadAsync()).Count, "A list that is being written is shown empty for the moment.");
			_ = await Assert.ThrowsExceptionAsync<IOException>(() => store.AddAsync(second), "A change waits for a list that can be read.");
		}

		Assert.IsFalse(File.Exists(path + ".corrupt"), "A list that is being written is not damaged.");
	}

	[TestMethod]
	public async Task ATimesFileThatIsInUseRefusesAChangeAndKeepsTheTimesOfTheOtherProjects()
	{
		string first = ProjectFile("First");
		string second = ProjectFile("Second");
		RecentProjectsStore store = CreateStore();

		_ = await store.RecordOpenedAsync(first);
		_ = await store.RecordOpenedAsync(second);

		string times = Path.Combine(_config, RecentProjectsStore.TimesFileName);
		string before = File.ReadAllText(times);

		using (new FileStream(times, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
			_ = await Assert.ThrowsExceptionAsync<IOException>(() => store.RecordOpenedAsync(first), "The times are not written from an empty read.");

		Assert.AreEqual(before, File.ReadAllText(times));
		Assert.IsTrue((await store.LoadAsync()).All(static entry => entry.LastOpenedUtc is not null), "Every project keeps its time.");
	}

	[TestMethod]
	public async Task AddsFromManyTasksAreAllKept()
	{
		RecentProjectsStore store = CreateStore();
		string[] files = [.. Enumerable.Range(0, 20).Select(index => ProjectFile("P" + index))];

		await Task.WhenAll(files.Select(file => store.AddAsync(file)));

		CollectionAssert.AreEquivalent(files, Paths(await CreateStore().LoadAsync()));
	}

	[TestMethod]
	public void TheListFileHasTheNameOfTheOldIde()
		=> Assert.AreEqual(Path.Combine(_config, "TombIDEProjects.xml"), CreateStore().ListFile);

	[TestMethod]
	public async Task ARemovedEntryIsRestoredAtItsPlaceWithTheTimeOfItsLastOpening()
	{
		string a = ProjectFile("A");
		string b = ProjectFile("B");
		string c = ProjectFile("C");
		RecentProjectsStore store = CreateStore();

		_ = await store.AddAsync(a);
		_ = await store.AddAsync(b);
		_ = await store.AddAsync(c);
		_ = await store.RecordOpenedAsync(b);

		RecentProject removed = (await store.LoadAsync())[1];

		Assert.IsNotNull(removed.LastOpenedUtc);
		Assert.IsTrue(await store.RemoveAsync(b));
		Assert.IsTrue(await store.RestoreAsync(removed, 1));

		IReadOnlyList<RecentProject> list = await store.LoadAsync();

		CollectionAssert.AreEqual(new[] { a, b, c }, Paths(list));
		Assert.AreEqual(removed.LastOpenedUtc, list[1].LastOpenedUtc, "The time of the last opening comes back with the entry.");
	}

	[TestMethod]
	public async Task RestoringAnEntryWhoseProjectIsListedAlreadyChangesNothing()
	{
		string a = ProjectFile("A");
		RecentProjectsStore store = CreateStore();
		int raised = 0;

		_ = await store.AddAsync(a);

		store.Changed += (_, _) => raised++;

		Assert.IsFalse(await store.RestoreAsync(new RecentProject(a, DateTime.UtcNow), 0));
		Assert.AreEqual(0, raised);
		Assert.AreEqual(1, (await store.LoadAsync()).Count);
	}

	[TestMethod]
	public async Task APlaceOutsideTheListIsTheFirstOrTheLast()
	{
		string a = ProjectFile("A");
		string b = ProjectFile("B");
		string c = ProjectFile("C");
		RecentProjectsStore store = CreateStore();

		_ = await store.AddAsync(a);

		Assert.IsTrue(await store.RestoreAsync(new RecentProject(b, null), 99));
		Assert.IsTrue(await store.RestoreAsync(new RecentProject(c, null), -5));

		CollectionAssert.AreEqual(new[] { c, a, b }, Paths(await store.LoadAsync()));
	}

	[TestMethod]
	public async Task EveryChangeOfTheListRaisesChangedAndAReadRaisesNothing()
	{
		string a = ProjectFile("A");
		string b = ProjectFile("B");
		RecentProjectsStore store = CreateStore();
		int raised = 0;

		store.Changed += (_, _) => raised++;

		_ = await store.LoadAsync();
		Assert.AreEqual(0, raised);

		_ = await store.AddAsync(a);
		_ = await store.AddAsync(a);
		Assert.AreEqual(1, raised, "An add that finds the project listed changes nothing.");

		_ = await store.AddAsync(b);
		_ = await store.RecordOpenedAsync(a);
		_ = await store.MoveAsync(b, -1);
		_ = await store.ReplaceAsync(b, ProjectFile("C"));
		_ = await store.RemoveAsync(a);
		Assert.AreEqual(6, raised);

		_ = await store.RemoveAsync(a);
		_ = await store.MoveAsync(ProjectFile("Unlisted"), 1);
		Assert.AreEqual(6, raised, "A change that finds nothing to change raises nothing.");
	}
}
