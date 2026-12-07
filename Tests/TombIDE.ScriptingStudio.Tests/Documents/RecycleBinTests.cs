using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.RecycleBin;
using System.IO;
using System.Runtime.InteropServices;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The recycle bin of the documents (plan T47f, parity inventory 6): a deleted file or folder is moved to the recycle bin, not erased, and a file that
/// changed since it was read is not deleted. The logic is tested over a fake bin; one test uses the real bin when the environment asks for it.
/// </summary>
[TestClass]
public class RecycleBinTests
{
	private static string NewFolder()
	{
		string folder = Path.Combine(Path.GetTempPath(), "studio-recycle", Guid.NewGuid().ToString("N"));

		Directory.CreateDirectory(folder);

		return folder;
	}

	[TestMethod]
	public async Task ADeletedFile_IsMovedToTheBin_NotErased()
	{
		string folder = NewFolder();
		var bin = new FakeBin();
		var fileSystem = new RecycleBinDocumentFileSystem(new LocalDocumentFileSystem(), bin);
		string path = Path.Combine(folder, "a.txt");

		await File.WriteAllTextAsync(path, "text");

		FileDeleteResult result = await fileSystem.DeleteAsync(path, await fileSystem.CaptureStampAsync(path));

		Assert.AreEqual(FileDeleteOutcome.Deleted, result.Outcome);
		CollectionAssert.AreEqual(new[] { path }, bin.Moved);
		Assert.IsFalse(File.Exists(path));
		Assert.IsTrue(File.Exists(Path.Combine(bin.TrashFolder, "a.txt")), "The file is in the bin, with its text.");
		Assert.AreEqual("text", File.ReadAllText(Path.Combine(bin.TrashFolder, "a.txt")));
	}

	[TestMethod]
	public async Task AFileThatChangedSinceItWasRead_IsNotDeleted()
	{
		string folder = NewFolder();
		var bin = new FakeBin();
		var fileSystem = new RecycleBinDocumentFileSystem(new LocalDocumentFileSystem(), bin);
		string path = Path.Combine(folder, "a.txt");

		await File.WriteAllTextAsync(path, "text");

		FileStamp stamp = await fileSystem.CaptureStampAsync(path);

		await File.WriteAllTextAsync(path, "changed by another program, longer");

		FileDeleteResult result = await fileSystem.DeleteAsync(path, stamp);

		Assert.AreEqual(FileDeleteOutcome.ExternalFileConflict, result.Outcome, "The conflict guarantee of the store holds.");
		Assert.AreEqual(0, bin.Moved.Count);
		Assert.IsTrue(File.Exists(path));
	}

	[TestMethod]
	public async Task ADeletedFolder_IsMovedToTheBinWithItsContent()
	{
		string folder = NewFolder();
		var bin = new FakeBin();
		var fileSystem = new RecycleBinDocumentFileSystem(new LocalDocumentFileSystem(), bin);
		string target = Path.Combine(folder, "levels");

		Directory.CreateDirectory(target);
		await File.WriteAllTextAsync(Path.Combine(target, "one.txt"), "1");

		FileDeleteResult result = await fileSystem.DeleteDirectoryAsync(target);

		Assert.AreEqual(FileDeleteOutcome.Deleted, result.Outcome);
		Assert.IsFalse(Directory.Exists(target));
		Assert.IsTrue(File.Exists(Path.Combine(bin.TrashFolder, "levels", "one.txt")));
	}

	[TestMethod]
	public async Task AFailingBin_IsAResultNotAnException_AndTheFileStays()
	{
		string folder = NewFolder();
		var bin = new FakeBin { Failure = new IOException("The file is in use.") };
		var fileSystem = new RecycleBinDocumentFileSystem(new LocalDocumentFileSystem(), bin);
		string path = Path.Combine(folder, "a.txt");

		await File.WriteAllTextAsync(path, "text");

		FileDeleteResult result = await fileSystem.DeleteAsync(path, await fileSystem.CaptureStampAsync(path));

		Assert.AreEqual(FileDeleteOutcome.DeleteFailed, result.Outcome);
		Assert.AreEqual("The file is in use.", result.Failure!.Message);
		Assert.IsTrue(File.Exists(path));
	}

	[TestMethod]
	public void TheStoreOfTheStudio_DeletesThroughTheBin_AndTheTabClosesWithTheFile() => WpfTestHost.RunAsync(async () =>
	{
		var bin = new FakeBin();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IRecycleBin>(bin));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.Root, "Notes.txt");
		EditorTab tab = (await documents.OpenAsync(path))!;

		documents.Store.TryGetSnapshot(tab.DocumentUri, out DocumentSnapshot? snapshot);

		var deleted = await documents.Coordinator.DeleteAsync(new DocumentDeleteRequest(snapshot!.Identity, snapshot.OnDiskStamp));

		Assert.AreEqual(DocumentDeleteOutcome.Deleted, deleted.StoreResult?.Outcome);
		CollectionAssert.AreEqual(new[] { path }, bin.Moved);
		Assert.IsFalse(File.Exists(path));
		Assert.IsTrue(File.Exists(Path.Combine(bin.TrashFolder, "Notes.txt")), "Recoverable: the file is in the bin.");
	});

	[TestMethod]
	public void AFolderOfTheProject_IsDeletedThroughTheBinByTheStore() => WpfTestHost.RunAsync(async () =>
	{
		var bin = new FakeBin();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IRecycleBin>(bin));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string folder = Path.Combine(studio.ScriptFolder, "Old");

		Directory.CreateDirectory(folder);
		await File.WriteAllTextAsync(Path.Combine(folder, "x.txt"), "x");

		var deleted = await documents.Coordinator.DeleteFolderAsync(new DocumentFolderDeleteRequest(folder));

		Assert.AreEqual(DocumentFolderDeleteOutcome.Deleted, deleted.StoreResult?.Outcome);
		CollectionAssert.AreEqual(new[] { folder }, bin.Moved);
		Assert.IsFalse(Directory.Exists(folder));
	});

	[TestMethod]
	public void TheWindowsRecycleBin_KnowsThatANetworkShareHasNoBin()
	{
		var bin = new WindowsRecycleBin();

		Assert.IsFalse(bin.CanRecycle(@"\\server\share\Project\Script.txt.backup"), "The shell deletes on a share for good, without a question.");
		Assert.IsFalse(bin.CanRecycle(""), "A path that cannot be judged is not binned.");

		string systemDrive = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows))!;

		Assert.IsTrue(bin.CanRecycle(Path.Combine(systemDrive, "Users", "x.backup")), "A fixed local drive has a bin.");
	}

	[TestMethod]
	public void TheResultOfTheShell_BecomesAnIOException_WhateverErrorItCarries()
	{
		var shellError = new COMException("The shell failed.", unchecked((int)0x80004005));

		// The raw error of the shell is no IOException, so it travels as the inner exception of one.
		IOException wrapped = Assert.ThrowsException<IOException>(() => WindowsRecycleBin.ThrowUnlessMoved("x.txt", new RecycleResult(RecycleOutcome.Failed, Failure: shellError)));

		Assert.AreSame(shellError, wrapped.InnerException);
		StringAssert.Contains(wrapped.Message, "x.txt");

		var refusal = new IOException("refused");

		Assert.AreSame(refusal, Assert.ThrowsException<IOException>(() => WindowsRecycleBin.ThrowUnlessMoved("x.txt", new RecycleResult(RecycleOutcome.Refused, Failure: refusal))));
		Assert.IsNull(Assert.ThrowsException<IOException>(() => WindowsRecycleBin.ThrowUnlessMoved("x.txt", new RecycleResult(RecycleOutcome.Canceled))).InnerException);

		WindowsRecycleBin.ThrowUnlessMoved("x.txt", new RecycleResult(RecycleOutcome.Recycled, "recycled-item"));
		WindowsRecycleBin.ThrowUnlessMoved("x.txt", new RecycleResult(RecycleOutcome.LocationUnknown, Failure: new IOException("unknown")));
	}

	// The real recycle bin: asked for with TOMBIDE_TEST_REAL_RECYCLE_BIN=1, because it leaves a small file in the recycle bin of whoever runs it.
	[TestMethod]
	public async Task TheRealRecycleBin_TakesTheFile()
	{
		if (Environment.GetEnvironmentVariable("TOMBIDE_TEST_REAL_RECYCLE_BIN") != "1")
			Assert.Inconclusive("Set TOMBIDE_TEST_REAL_RECYCLE_BIN=1 to move a small temporary file into the real recycle bin.");

		string folder = NewFolder();
		string path = Path.Combine(folder, "studio-recycle-bin-test.txt");
		string? root = null;   // every volume: the temporary folder may be on any of them

		await File.WriteAllTextAsync(path, "delete me");

		long before = CountItems(root);

		new WindowsRecycleBin().Move(path);

		Assert.IsFalse(File.Exists(path));
		Assert.AreEqual(before + 1, CountItems(root), "The recycle bin holds one more item.");
	}

	private static long CountItems(string? root)
	{
		var info = new ShQueryRecycleBinInfo { Size = Marshal.SizeOf<ShQueryRecycleBinInfo>() };

		Assert.AreEqual(0, SHQueryRecycleBin(root, ref info));

		return info.NumItems;
	}

	[DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHQueryRecycleBinW")]
	private static extern int SHQueryRecycleBin(string? rootPath, ref ShQueryRecycleBinInfo info);

	[StructLayout(LayoutKind.Sequential)]
	private struct ShQueryRecycleBinInfo
	{
		public int Size;
		public long TotalSize;
		public long NumItems;
	}

	private sealed class FakeBin : IRecycleBin
	{
		public string TrashFolder { get; } = NewFolder();

		public List<string> Moved { get; } = [];

		public Exception? Failure { get; init; }

		public bool CanRecycle(string path)
			=> true;

		public void Move(string path)
		{
			if (Failure is not null)
				throw Failure;

			Moved.Add(path);

			string destination = Path.Combine(TrashFolder, Path.GetFileName(path));

			if (Directory.Exists(path))
				Directory.Move(path, destination);
			else
				File.Move(path, destination);
		}
	}
}
