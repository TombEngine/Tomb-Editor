using Nickelony.Toolkit.ArchiveExtraction;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.IO.Compression;
using System.Text;
using TombIDE.Core.Extraction;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;

namespace TombIDE.Core.Tests.Extraction;

/// <summary>
/// The extraction of archives through Core (plan step 3.1). Every case that the characterization tests pin for the legacy <c>FileExtractionService</c> (plan step 0.2) holds
/// here too, and the service is asynchronous with progress and cancellation.
/// </summary>
[TestClass]
public class ArchiveExtractionTests
{
	private FixtureWorkspace _workspace = null!;
	private readonly ToolkitArchiveExtractor _extractor = new();

	private string Root => _workspace.Root;

	private string Target => Path.Combine(Root, "target");

	[TestInitialize]
	public void CreateWorkspace()
	{
		_workspace = new FixtureWorkspace();
		_ = Directory.CreateDirectory(Target);
	}

	[TestCleanup]
	public void DeleteWorkspace()
		=> _workspace.Dispose();

	[TestMethod]
	public async Task ItWritesFilesAndFoldersBelowTheTarget()
	{
		using ZipArchive archive = Zips.InMemory("Engine/", "Engine/Bin/game.exe", "readme.txt");

		ArchiveExtractionResult result = await _extractor.ExtractAsync(archive.Entries, Target);

		Assert.IsTrue(Directory.Exists(Path.Combine(Target, "Engine")));
		Assert.IsTrue(File.Exists(Path.Combine(Target, "Engine", "Bin", "game.exe")));
		Assert.IsTrue(File.Exists(Path.Combine(Target, "readme.txt")));
		Assert.AreEqual(new ArchiveExtractionResult(2, 0, 2), result, "The folders are counted whether or not an entry names them: Engine and Engine/Bin.");
	}

	[TestMethod]
	public async Task AnEntryWhoseNameIsNotAPathIsRefusedAsUnsafeBeforeAnythingIsWritten()
	{
		using ZipArchive archive = Zips.InMemory("readme.txt", "   ");

		_ = await Assert.ThrowsExceptionAsync<InvalidDataException>(() => _extractor.ExtractAsync(archive.Entries, Target));

		Assert.AreEqual(0, Directory.GetFileSystemEntries(Target).Length);
	}

	[TestMethod]
	public async Task ASubPathToTrimIsRemovedFromTheEntries()
	{
		using ZipArchive archive = Zips.InMemory("Engine/Bin/x64/game.exe", "outside.txt");

		_ = await _extractor.ExtractAsync(archive.Entries, Target, new ArchiveExtractionOptions { PathPrefixToTrim = "Engine/Bin/" });

		Assert.IsTrue(File.Exists(Path.Combine(Target, "x64", "game.exe")));
		Assert.IsTrue(File.Exists(Path.Combine(Target, "outside.txt")), "An entry outside of the prefix keeps its file name");
	}

	[TestMethod]
	public async Task AHiddenFileThatIsThereIsReplaced()
	{
		string existing = Path.Combine(Target, "readme.txt");

		File.WriteAllText(existing, "old");
		File.SetAttributes(existing, FileAttributes.Hidden);

		using ZipArchive archive = Zips.InMemory("readme.txt");

		ArchiveExtractionResult result = await _extractor.ExtractAsync(archive.Entries, Target);

		Assert.AreEqual(1, result.FilesWritten);
		Assert.AreNotEqual("old", File.ReadAllText(existing));
		CollectionAssert.AreEqual(new[] { existing }, Directory.GetFiles(Target));
	}

	[TestMethod]
	public async Task AnEntryThatFailsHalfWayLeavesTheFileThatWasThere()
	{
		string existing = Path.Combine(Target, "notes.txt");

		File.WriteAllText(existing, "old");

		using var stream = new FailingReadStream(ArchiveWithLargeEntry("notes.txt"));
		using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

		// The central directory is read; from here on, a read past the middle of the archive fails, after the first part of the entry was written.
		stream.FailReadsFrom = stream.Length / 2;

		_ = await Assert.ThrowsExceptionAsync<IOException>(() => _extractor.ExtractAsync(archive.Entries, Target));

		Assert.AreEqual("old", File.ReadAllText(existing), "The file is not replaced by a part of the entry");
		CollectionAssert.AreEqual(new[] { existing }, Directory.GetFiles(Target), "No partial file is left");
	}

	// An entry that does not compress much, so that its data fills most of the archive.
	private static byte[] ArchiveWithLargeEntry(string entryName)
	{
		var text = new StringBuilder();
		uint seed = 12345;

		for (int i = 0; i < 400000; i++)
		{
			seed = (seed * 1103515245) + 12345;
			_ = text.Append((char)('a' + ((seed >> 16) % 16)));
		}

		using var memory = new MemoryStream();

		using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
		{
			using Stream entry = archive.CreateEntry(entryName).Open();
			entry.Write(Encoding.ASCII.GetBytes(text.ToString()));
		}

		return memory.ToArray();
	}

	private sealed class FailingReadStream(byte[] content) : MemoryStream(content, writable: false)
	{
		public long FailReadsFrom { get; set; } = long.MaxValue;

		public override int Read(byte[] buffer, int offset, int count)
		{
			if (Position + count > FailReadsFrom)
				throw new IOException("The archive cannot be read any more.");

			return base.Read(buffer, offset, count);
		}

		public override int Read(Span<byte> buffer)
		{
			if (Position + buffer.Length > FailReadsFrom)
				throw new IOException("The archive cannot be read any more.");

			return base.Read(buffer);
		}
	}

	[TestMethod]
	public async Task WithOverwriteOffAFileThatIsThereStays()
	{
		string existing = Path.Combine(Target, "readme.txt");
		File.WriteAllText(existing, "mine");
		using ZipArchive archive = Zips.InMemory("readme.txt");

		ArchiveExtractionResult result = await _extractor.ExtractAsync(archive.Entries, Target, new ArchiveExtractionOptions { Overwrite = false });

		Assert.AreEqual("mine", File.ReadAllText(existing));
		Assert.AreEqual(1, result.FilesSkipped);
	}

	[TestMethod]
	public async Task WithOverwriteOnAFileThatIsThereIsReplaced()
	{
		string existing = Path.Combine(Target, "readme.txt");
		File.WriteAllText(existing, "mine");
		using ZipArchive archive = Zips.InMemory("readme.txt");

		_ = await _extractor.ExtractAsync(archive.Entries, Target);

		Assert.AreEqual("content", File.ReadAllText(existing));
	}

	[TestMethod]
	public async Task ItReportsProgressForEveryEntryAndTheLastOneIsComplete()
	{
		using ZipArchive archive = Zips.InMemory("Engine/", "Engine/a.txt", "b.txt");
		var reports = new List<ArchiveExtractionProgress>();

		_ = await _extractor.ExtractAsync(archive.Entries, Target, progress: new ImmediateProgress<ArchiveExtractionProgress>(reports.Add));

		Assert.AreEqual(3, reports.Count);
		Assert.AreEqual(new ArchiveExtractionProgress(3, 3, "b.txt"), reports[^1]);
		CollectionAssert.AreEqual(new[] { 1, 2, 3 }, reports.Select(static report => report.Processed).ToArray());
	}

	[TestMethod]
	[DataRow("../outside.txt")]
	[DataRow("Engine/../../outside.txt")]
	[DataRow(@"..\outside.txt")]
	[DataRow(@"Engine\..\..\outside.txt")]
	[DataRow("../target-sibling/outside.txt")]
	[DataRow("../")]
	public async Task AnEntryThatClimbsOutOfTheTargetIsRejected(string entryName)
	{
		using ZipArchive archive = Zips.InMemory(entryName);

		_ = await Assert.ThrowsExceptionAsync<InvalidDataException>(() => _extractor.ExtractAsync(archive.Entries, Target));

		Assert.IsFalse(File.Exists(Path.Combine(Root, "outside.txt")));
		Assert.IsFalse(Directory.Exists(Path.Combine(Root, "target-sibling")));
	}

	[TestMethod]
	public async Task ARootedEntryIsRejected()
	{
		string rooted = Path.Combine(Root, "rooted-outside.txt");
		using ZipArchive archive = Zips.InMemory(rooted.Replace('\\', '/'));

		_ = await Assert.ThrowsExceptionAsync<InvalidDataException>(() => _extractor.ExtractAsync(archive.Entries, Target));

		Assert.IsFalse(File.Exists(rooted));
	}

	[TestMethod]
	[DataRow(@"\abs.txt")]
	[DataRow("C:rel.txt")]
	[DataRow(@"\\server\share\x.txt")]
	public async Task ARootedEntryExtractsNothingAtAll(string entryName)
	{
		using ZipArchive archive = Zips.InMemory("good.txt", entryName);

		_ = await Assert.ThrowsExceptionAsync<InvalidDataException>(() => _extractor.ExtractAsync(archive.Entries, Target));

		Assert.AreEqual(0, Directory.GetFileSystemEntries(Target).Length);
	}

	[TestMethod]
	[DataRow("file.txt:stream")]
	[DataRow("Engine/file.txt:Zone.Identifier")]
	public async Task AnEntryWithAColonIsRejectedBecauseItWouldWriteAHiddenStream(string entryName)
	{
		using ZipArchive archive = Zips.InMemory("good.txt", entryName);

		_ = await Assert.ThrowsExceptionAsync<InvalidDataException>(() => _extractor.ExtractAsync(archive.Entries, Target));

		Assert.AreEqual(0, Directory.GetFileSystemEntries(Target).Length);
	}

	[TestMethod]
	public async Task OneBadEntryAmongGoodOnesExtractsNothing()
	{
		using ZipArchive archive = Zips.InMemory("good.txt", "../bad.txt");

		_ = await Assert.ThrowsExceptionAsync<InvalidDataException>(() => _extractor.ExtractAsync(archive.Entries, Target));

		Assert.IsFalse(File.Exists(Path.Combine(Target, "good.txt")));
	}

	[TestMethod]
	public async Task ANameThatOnlyStartsWithTwoDotsDoesNotClimb()
	{
		using ZipArchive archive = Zips.InMemory("..hidden.txt", "a/..b/c.txt");

		_ = await _extractor.ExtractAsync(archive.Entries, Target);

		Assert.IsTrue(File.Exists(Path.Combine(Target, "..hidden.txt")));
		Assert.IsTrue(File.Exists(Path.Combine(Target, "a", "..b", "c.txt")));
	}

	[TestMethod]
	public async Task AnEntryThatClimbsAndComesBackIntoTheTargetIsAccepted()
	{
		using ZipArchive archive = Zips.InMemory("a/../b.txt");

		_ = await _extractor.ExtractAsync(archive.Entries, Target);

		Assert.IsTrue(File.Exists(Path.Combine(Target, "b.txt")));
	}

	[TestMethod]
	public void ConfinedPathResolverAcceptsATargetThatIsTheRootOfADrive()
	{
		// Nothing is written: the root of the drive of the temp folder is only a string here.
		string driveRoot = Path.GetPathRoot(Path.GetFullPath(Root)) ?? string.Empty;

		Assert.AreEqual(Path.Combine(driveRoot, "Engine", "game.exe"), ConfinedPathResolver.Resolve(driveRoot, "Engine/game.exe"));
		Assert.AreEqual(Path.Combine(driveRoot, "readme.txt"), ConfinedPathResolver.Resolve(driveRoot, "readme.txt"));
		Assert.AreEqual(Path.Combine(driveRoot, "x"), ConfinedPathResolver.Resolve(driveRoot, "../x"), "A drive root has no parent to climb to, so the path stays in it");
	}

	[TestMethod]
	public void ConfinedPathResolverConfinesATargetOnAShare()
	{
		const string target = @"\\server\share\target";

		Assert.AreEqual(@"\\server\share\target\Engine\game.exe", ConfinedPathResolver.Resolve(target, "Engine/game.exe"));
		Assert.AreEqual(@"\\server\share\target\b.txt", ConfinedPathResolver.Resolve(target, "a/../b.txt"));
		Assert.AreEqual(@"\\server\share\target\b.txt", ConfinedPathResolver.Resolve(target + @"\", "b.txt"));

		foreach (string escaping in new[] { "../outside.txt", @"..\outside.txt", "../target-sibling/x.txt", "../../other/x.txt", "a/../../x.txt" })
			_ = Assert.ThrowsException<InvalidDataException>(() => ConfinedPathResolver.Resolve(target, escaping), escaping);
	}

	[TestMethod]
	public void ConfinedPathResolverAcceptsATargetThatIsTheRootOfAShare()
	{
		Assert.AreEqual(@"\\server\share\Engine\game.exe", ConfinedPathResolver.Resolve(@"\\server\share\", "Engine/game.exe"));
		Assert.AreEqual(@"\\server\share\Engine\game.exe", ConfinedPathResolver.Resolve(@"\\server\share", "Engine/game.exe"));
		Assert.AreEqual(@"\\server\share\x", ConfinedPathResolver.Resolve(@"\\server\share\", "../x"), "A share root has no parent to climb to, so the path stays in it");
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
	public void ConfinedPathResolverRejectsEveryRootedEntryWhateverTheTargetIs(string entry)
	{
		string driveRoot = Path.GetPathRoot(Path.GetFullPath(Root)) ?? string.Empty;

		// The target that is a drive root is the one where "\abs.txt" and "C:rel.txt" would otherwise land inside it.
		foreach (string target in new[] { driveRoot, Target, @"\\server\share", @"\\server\share\target" })
			_ = Assert.ThrowsException<InvalidDataException>(() => ConfinedPathResolver.Resolve(target, entry), target + " " + entry);
	}

	[TestMethod]
	[DataRow("a/..")]
	[DataRow("..")]
	[DataRow(".")]
	[DataRow("a/b/../..")]
	public async Task AFileEntryThatIsTheTargetFolderItselfIsRejectedBeforeAnythingIsWritten(string entryName)
	{
		using ZipArchive archive = Zips.InMemory("good.txt", "Engine/also-good.txt", entryName);

		_ = await Assert.ThrowsExceptionAsync<InvalidDataException>(() => _extractor.ExtractAsync(archive.Entries, Target));

		Assert.AreEqual(0, Directory.GetFileSystemEntries(Target).Length, "The entries before the bad one are not extracted");
	}

	[TestMethod]
	public async Task ADirectoryEntryThatIsTheTargetFolderItselfIsAccepted()
	{
		using ZipArchive archive = Zips.InMemory("./", "a/../", "x.txt");

		_ = await _extractor.ExtractAsync(archive.Entries, Target);

		Assert.IsTrue(File.Exists(Path.Combine(Target, "x.txt")));
	}

	[TestMethod]
	public async Task ARejectedArchiveCreatesNeitherTheTargetFolderNorAnythingElse()
	{
		string missing = Path.Combine(Root, "not-created", "target");
		using ZipArchive archive = Zips.InMemory("good.txt", "../bad.txt");

		_ = await Assert.ThrowsExceptionAsync<InvalidDataException>(() => _extractor.ExtractAsync(archive.Entries, missing));

		Assert.IsFalse(Directory.Exists(Path.GetDirectoryName(missing)));
	}

	[TestMethod]
	public async Task AnArchiveWithNothingToExtractStillCreatesTheTargetFolder()
	{
		string missing = Path.Combine(Root, "empty-archive-target");
		using ZipArchive archive = Zips.InMemory();

		_ = await _extractor.ExtractAsync(archive.Entries, missing);

		Assert.IsTrue(Directory.Exists(missing));
	}

	[TestMethod]
	public async Task AnEntryThatTheFilterLeavesOutIsNotWrittenAndNotChecked()
	{
		using ZipArchive archive = Zips.InMemory("engine.json", "../evil.json", "Engine/a.txt");
		var options = new ArchiveExtractionOptions { ShouldExtract = static name => !name.EndsWith(".json", StringComparison.Ordinal) };

		ArchiveExtractionResult result = await _extractor.ExtractAsync(archive.Entries, Target, options);

		Assert.AreEqual(1, result.FilesWritten);
		Assert.IsTrue(File.Exists(Path.Combine(Target, "Engine", "a.txt")));
		Assert.IsFalse(File.Exists(Path.Combine(Target, "engine.json")));
	}

	[TestMethod]
	public async Task ArchivesAreExtractedAsOneAndALaterArchiveReplacesAnEarlierOne()
	{
		string first = Zips.Write(Path.Combine(Root, "first.zip"), "first", "a.txt", "only-first.txt");
		string second = Zips.Write(Path.Combine(Root, "second.zip"), "second", "a.txt");

		ArchiveExtractionResult result = await _extractor.ExtractArchivesAsync([first, second], Target);

		Assert.AreEqual("second", File.ReadAllText(Path.Combine(Target, "a.txt")));
		Assert.AreEqual("first", File.ReadAllText(Path.Combine(Target, "only-first.txt")));
		Assert.AreEqual(3, result.FilesWritten);
	}

	[TestMethod]
	public async Task OneBadArchiveStopsTheWholeExtractionBeforeAnythingIsWritten()
	{
		string good = Zips.Write(Path.Combine(Root, "good.zip"), "good", "a.txt");
		string bad = Zips.Write(Path.Combine(Root, "bad.zip"), "bad", "../escape.txt");

		_ = await Assert.ThrowsExceptionAsync<InvalidDataException>(() => _extractor.ExtractArchivesAsync([good, bad], Target));

		Assert.AreEqual(0, Directory.GetFileSystemEntries(Target).Length);
		Assert.IsFalse(File.Exists(Path.Combine(Root, "escape.txt")));
	}

	[TestMethod]
	public async Task AFileThatIsNotAZipIsReportedByItsName()
	{
		string notZip = Path.Combine(Root, "broken.zip");
		File.WriteAllText(notZip, "this is not a zip file");

		InvalidDataException exception = await Assert.ThrowsExceptionAsync<InvalidDataException>(() => _extractor.ExtractArchivesAsync([notZip], Target));

		StringAssert.Contains(exception.Message, "broken.zip");
	}

	[TestMethod]
	public async Task ACanceledExtractionStopsBetweenEntriesAndKeepsWhatWasDone()
	{
		using ZipArchive archive = Zips.InMemory("a.txt", "b.txt", "c.txt");
		using var cancellation = new CancellationTokenSource();
		var progress = new ImmediateProgress<ArchiveExtractionProgress>(report =>
		{
			if (report.Processed == 1)
				cancellation.Cancel();
		});

		_ = await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => _extractor.ExtractAsync(archive.Entries, Target, progress: progress, cancellationToken: cancellation.Token));

		Assert.IsTrue(File.Exists(Path.Combine(Target, "a.txt")));
		Assert.IsFalse(File.Exists(Path.Combine(Target, "b.txt")));
	}

	[TestMethod]
	public async Task ACanceledTokenWritesNothing()
	{
		using ZipArchive archive = Zips.InMemory("a.txt");
		using var cancellation = new CancellationTokenSource();

		cancellation.Cancel();

		_ = await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => _extractor.ExtractAsync(archive.Entries, Path.Combine(Root, "never"), cancellationToken: cancellation.Token));

		Assert.IsFalse(Directory.Exists(Path.Combine(Root, "never")));
	}
}
