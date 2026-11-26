using System.IO.Compression;
using System.Text;
using TombIDE.ProjectMaster.Services.FileExtraction;

namespace TombIDE.Characterization.Tests.Extraction;

/// <summary>
/// Zip extraction is confined to its target folder (plan step 0.2): every extraction site of the legacy TombIDE goes through
/// <see cref="FileExtractionService.ExtractEntries"/>, which rejects an entry that would land outside of the target folder.
/// </summary>
[TestClass]
public class FileExtractionServiceTests
{
	private string _root = string.Empty;

	private string Target => Path.Combine(_root, "target");

	[TestInitialize]
	public void CreateFolders()
	{
		_root = Path.Combine(Path.GetTempPath(), "file-extraction-tests", Guid.NewGuid().ToString("N"));
		_ = Directory.CreateDirectory(Target);
	}

	[TestCleanup]
	public void DeleteFolders()
	{
		try
		{
			Directory.Delete(_root, recursive: true);
		}
		catch (IOException)
		{
			// A scanner can hold a file for a moment. A leftover temp folder is not a test failure (the same as in FixtureWorkspace).
		}
		catch (UnauthorizedAccessException)
		{
		}
	}

	private static ZipArchive CreateArchive(params string[] entryNames)
	{
		var stream = new MemoryStream();

		using (var writer = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
		{
			foreach (string entryName in entryNames)
			{
				ZipArchiveEntry entry = writer.CreateEntry(entryName);

				if (entryName.EndsWith('/'))
					continue;

				using Stream entryStream = entry.Open();
				entryStream.Write(Encoding.UTF8.GetBytes("content"));
			}
		}

		stream.Position = 0;

		return new ZipArchive(stream, ZipArchiveMode.Read);
	}

	[TestMethod]
	public void ExtractEntries_WritesFilesAndFoldersBelowTheTarget()
	{
		using ZipArchive archive = CreateArchive("Engine/", "Engine/Bin/game.exe", "readme.txt");

		new FileExtractionService().ExtractEntries(archive.Entries, Target);

		Assert.IsTrue(Directory.Exists(Path.Combine(Target, "Engine")));
		Assert.IsTrue(File.Exists(Path.Combine(Target, "Engine", "Bin", "game.exe")));
		Assert.IsTrue(File.Exists(Path.Combine(Target, "readme.txt")));
	}

	[TestMethod]
	public void ExtractEntries_WithASubPathToTrim_TrimsThePrefix()
	{
		using ZipArchive archive = CreateArchive("Engine/Bin/x64/game.exe");

		new FileExtractionService().ExtractEntries(archive.Entries, Target, subPathToTrim: "Engine/Bin/");

		Assert.IsTrue(File.Exists(Path.Combine(Target, "x64", "game.exe")));
	}

	[TestMethod]
	public void ExtractEntries_WithOverwriteOff_KeepsAnExistingFile()
	{
		string existing = Path.Combine(Target, "readme.txt");
		File.WriteAllText(existing, "mine");
		using ZipArchive archive = CreateArchive("readme.txt");

		new FileExtractionService().ExtractEntries(archive.Entries, Target, overwrite: false);

		Assert.AreEqual("mine", File.ReadAllText(existing));
	}

	[TestMethod]
	public void ExtractEntries_ReportsProgressForEveryEntry()
	{
		using ZipArchive archive = CreateArchive("Engine/", "Engine/a.txt", "b.txt");
		int processed = 0;

		new FileExtractionService().ExtractEntries(archive.Entries, Target, entryProcessed: () => processed++);

		Assert.AreEqual(3, processed);
	}

	[TestMethod]
	[DataRow("../outside.txt")]
	[DataRow("Engine/../../outside.txt")]
	[DataRow(@"..\outside.txt")]
	[DataRow(@"Engine\..\..\outside.txt")]
	[DataRow("../target-sibling/outside.txt")]
	[DataRow("../")]
	public void ExtractEntries_RejectsAnEntryThatClimbsOutOfTheTarget(string entryName)
	{
		using ZipArchive archive = CreateArchive(entryName);

		_ = Assert.ThrowsException<InvalidDataException>(() => new FileExtractionService().ExtractEntries(archive.Entries, Target));

		Assert.IsFalse(File.Exists(Path.Combine(_root, "outside.txt")));
		Assert.IsFalse(Directory.Exists(Path.Combine(_root, "target-sibling")));
	}

	[TestMethod]
	public void ExtractEntries_RejectsARootedEntry()
	{
		string rooted = Path.Combine(_root, "rooted-outside.txt");
		using ZipArchive archive = CreateArchive(rooted.Replace('\\', '/'));

		_ = Assert.ThrowsException<InvalidDataException>(() => new FileExtractionService().ExtractEntries(archive.Entries, Target));

		Assert.IsFalse(File.Exists(rooted));
	}

	[TestMethod]
	public void ExtractEntries_WithOneBadEntry_ExtractsNothing()
	{
		using ZipArchive archive = CreateArchive("good.txt", "../bad.txt");

		_ = Assert.ThrowsException<InvalidDataException>(() => new FileExtractionService().ExtractEntries(archive.Entries, Target));

		Assert.IsFalse(File.Exists(Path.Combine(Target, "good.txt")));
	}

	[TestMethod]
	public void ExtractEntries_AcceptsANameThatOnlyStartsLikeTheTarget()
	{
		// A file name that merely begins with two dots does not climb.
		using ZipArchive archive = CreateArchive("..hidden.txt", "a/..b/c.txt");

		new FileExtractionService().ExtractEntries(archive.Entries, Target);

		Assert.IsTrue(File.Exists(Path.Combine(Target, "..hidden.txt")));
		Assert.IsTrue(File.Exists(Path.Combine(Target, "a", "..b", "c.txt")));
	}

	[TestMethod]
	public void ExtractEntries_AcceptsAnEntryThatClimbsAndComesBackIntoTheTarget()
	{
		using ZipArchive archive = CreateArchive("a/../b.txt");

		new FileExtractionService().ExtractEntries(archive.Entries, Target);

		Assert.IsTrue(File.Exists(Path.Combine(Target, "b.txt")));
	}

	[TestMethod]
	public void ResolveConfinedPath_AcceptsATargetThatIsTheRootOfADrive()
	{
		// Nothing is written: the root of the drive of the temp folder is only a string here.
		string driveRoot = Path.GetPathRoot(Path.GetFullPath(_root))!;

		Assert.AreEqual(Path.Combine(driveRoot, "Engine", "game.exe"), FileExtractionService.ResolveConfinedPath(driveRoot, "Engine/game.exe"));
		Assert.AreEqual(Path.Combine(driveRoot, "readme.txt"), FileExtractionService.ResolveConfinedPath(driveRoot, "readme.txt"));
		Assert.AreEqual(Path.Combine(driveRoot, "x"), FileExtractionService.ResolveConfinedPath(driveRoot, "../x"), "A drive root has no parent to climb to, so the path stays in it");
	}

	[TestMethod]
	public void ResolveConfinedPath_ConfinesATargetOnAShare()
	{
		const string target = @"\\server\share\target";

		Assert.AreEqual(@"\\server\share\target\Engine\game.exe", FileExtractionService.ResolveConfinedPath(target, "Engine/game.exe"));
		Assert.AreEqual(@"\\server\share\target\b.txt", FileExtractionService.ResolveConfinedPath(target, "a/../b.txt"));
		Assert.AreEqual(@"\\server\share\target\b.txt", FileExtractionService.ResolveConfinedPath(target + @"\", "b.txt"));

		foreach (string escaping in new[] { "../outside.txt", @"..\outside.txt", "../target-sibling/x.txt", "../../other/x.txt", "a/../../x.txt" })
			_ = Assert.ThrowsException<InvalidDataException>(() => FileExtractionService.ResolveConfinedPath(target, escaping), escaping);
	}

	[TestMethod]
	public void ResolveConfinedPath_AcceptsATargetThatIsTheRootOfAShare()
	{
		Assert.AreEqual(@"\\server\share\Engine\game.exe", FileExtractionService.ResolveConfinedPath(@"\\server\share\", "Engine/game.exe"));
		Assert.AreEqual(@"\\server\share\Engine\game.exe", FileExtractionService.ResolveConfinedPath(@"\\server\share", "Engine/game.exe"));
		Assert.AreEqual(@"\\server\share\x", FileExtractionService.ResolveConfinedPath(@"\\server\share\", "../x"), "A share root has no parent to climb to, so the path stays in it");
	}

	[TestMethod]
	[DataRow(@"\abs.txt")]
	[DataRow("/abs.txt")]
	[DataRow(@"\Engine\abs.txt")]
	[DataRow("C:rel.txt")]
	[DataRow(@"C:\abs.txt")]
	[DataRow("c:/abs.txt")]
	[DataRow(@"\\server\share\x.txt")]
	[DataRow("//server/share/x.txt")]
	public void ResolveConfinedPath_RejectsEveryRootedEntryWhateverTheTargetIs(string entry)
	{
		string driveRoot = Path.GetPathRoot(Path.GetFullPath(_root))!;

		// The target that is a drive root is the one where "\abs.txt" and "C:rel.txt" would otherwise land inside it.
		foreach (string target in new[] { driveRoot, Target, @"\\server\share", @"\\server\share\target" })
			_ = Assert.ThrowsException<InvalidDataException>(() => FileExtractionService.ResolveConfinedPath(target, entry), target + " " + entry);
	}

	[TestMethod]
	[DataRow(@"\abs.txt")]
	[DataRow("C:rel.txt")]
	[DataRow(@"\\server\share\x.txt")]
	public void ExtractEntries_RejectsARootedEntryAndExtractsNothing(string entryName)
	{
		using ZipArchive archive = CreateArchive("good.txt", entryName);

		_ = Assert.ThrowsException<InvalidDataException>(() => new FileExtractionService().ExtractEntries(archive.Entries, Target));

		Assert.IsFalse(File.Exists(Path.Combine(Target, "good.txt")));
		Assert.AreEqual(0, Directory.GetFileSystemEntries(Target).Length);
	}

	[TestMethod]
	[DataRow("a/..")]
	[DataRow("..")]
	[DataRow(".")]
	[DataRow("a/b/../..")]
	public void ExtractEntries_RejectsAFileEntryThatIsTheTargetFolderItselfBeforeWritingAnything(string entryName)
	{
		using ZipArchive archive = CreateArchive("good.txt", "Engine/also-good.txt", entryName);

		_ = Assert.ThrowsException<InvalidDataException>(() => new FileExtractionService().ExtractEntries(archive.Entries, Target));

		Assert.AreEqual(0, Directory.GetFileSystemEntries(Target).Length, "The entries before the bad one are not extracted");
	}

	[TestMethod]
	public void ExtractEntries_AcceptsADirectoryEntryThatIsTheTargetFolderItself()
	{
		using ZipArchive archive = CreateArchive("./", "a/../", "x.txt");

		new FileExtractionService().ExtractEntries(archive.Entries, Target);

		Assert.IsTrue(File.Exists(Path.Combine(Target, "x.txt")));
	}

	[TestMethod]
	public void ExtractEntries_CreatesNeitherTheTargetFolderNorAnythingElseForARejectedArchive()
	{
		string missing = Path.Combine(_root, "not-created", "target");
		using ZipArchive archive = CreateArchive("good.txt", "../bad.txt");

		_ = Assert.ThrowsException<InvalidDataException>(() => new FileExtractionService().ExtractEntries(archive.Entries, missing));

		Assert.IsFalse(Directory.Exists(Path.GetDirectoryName(missing)));
	}

	[TestMethod]
	public void ExtractEntries_StillCreatesTheTargetFolderForAnArchiveWithNothingToExtract()
	{
		string missing = Path.Combine(_root, "empty-archive-target");
		using ZipArchive archive = CreateArchive();

		new FileExtractionService().ExtractEntries(archive.Entries, missing);

		Assert.IsTrue(Directory.Exists(missing));
	}
}
