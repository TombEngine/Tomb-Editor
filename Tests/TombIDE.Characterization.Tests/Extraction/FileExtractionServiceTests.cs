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
		=> Directory.Delete(_root, recursive: true);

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
}
