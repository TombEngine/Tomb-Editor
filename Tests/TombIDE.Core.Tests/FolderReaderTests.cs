using TombIDE.Core.Tests.Support;

namespace TombIDE.Core.Tests;

/// <summary>
/// The listing of the folders that a caller removes from: it reads hidden files, matches the pattern as the system does, and goes through no link (the link probe of the Toolkit decides, so a
/// placeholder of a cloud-sync provider, which only carries the reparse-point attribute, is listed).
/// </summary>
[TestClass]
public class FolderReaderTests
{
	private string _folder = string.Empty;

	[TestInitialize]
	public void Create()
	{
		_folder = Path.Combine(Path.GetTempPath(), "tombide-folderreader-" + Guid.NewGuid().ToString("N"));

		_ = Directory.CreateDirectory(_folder);
	}

	[TestCleanup]
	public void Delete()
	{
		foreach (string link in Directory.GetDirectories(_folder).Where(static folder => new DirectoryInfo(folder).LinkTarget is not null))
			Directory.Delete(link);

		Directory.Delete(_folder, recursive: true);
	}

	[TestMethod]
	public void TheOwnFilesAreMatchedByThePattern_AndTheHiddenOnesAreListed()
	{
		File.WriteAllText(Path.Combine(_folder, "a.log"), "a");
		File.WriteAllText(Path.Combine(_folder, "b.txt"), "b");
		File.WriteAllText(Path.Combine(_folder, "hidden.log"), "h");
		File.SetAttributes(Path.Combine(_folder, "hidden.log"), FileAttributes.Hidden);

		string[] names = [.. FolderReader.GetOwnFiles(_folder, "*.log").Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal)];

		CollectionAssert.AreEqual(new[] { "a.log", "hidden.log" }, names);
	}

	[TestMethod]
	[DataRow("*.*")]
	[DataRow("*")]
	[DataRow("foo.*")]
	[DataRow("a?")]
	[DataRow("*.")]
	[DataRow("*.log")]
	[DataRow("f*.l*")]
	[DataRow("a.log")]
	public void ThePatternMeansWhatItMeansToDirectoryEnumerateFiles(string pattern)
	{
		foreach (string name in new[] { "a.log", "b.txt", "noext", "foo", "foo.log", "foo.tar.gz", "ab", "a", "abc" })
			File.WriteAllText(Path.Combine(_folder, name), name);

		string[] expected = [.. Directory.EnumerateFiles(_folder, pattern).Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal)];
		string[] actual = [.. FolderReader.GetOwnFiles(_folder, pattern).Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal)];

		CollectionAssert.AreEqual(expected, actual, pattern);
	}

	[TestMethod]
	public void ASearchThatMustNotMissAFolderSaysThatItCannotReadOne_AndCanBeCanceled()
	{
		string inner = Path.Combine(_folder, "inner");
		string file = Path.Combine(inner, "a.prj2");

		_ = Directory.CreateDirectory(inner);
		File.WriteAllText(file, "a");

		Assert.AreEqual(0, FolderReader.EnumerateFiles(_folder, "*.prj2", includeSubfolders: false, CancellationToken.None).Count());
		CollectionAssert.AreEqual(new[] { file }, FolderReader.EnumerateFiles(_folder, "*.prj2", includeSubfolders: true, CancellationToken.None).ToArray());
		_ = Assert.ThrowsException<DirectoryNotFoundException>(() => FolderReader.EnumerateFiles(Path.Combine(_folder, "gone"), "*.prj2", includeSubfolders: true, CancellationToken.None).Count());
		_ = Assert.ThrowsException<OperationCanceledException>(() => FolderReader.EnumerateFiles(_folder, "*.prj2", includeSubfolders: true, new CancellationToken(true)).Count());

		if (!Junctions.TryCreate(Path.Combine(_folder, "loop"), _folder))
			Assert.Inconclusive("This machine cannot make a junction.");

		CollectionAssert.AreEqual(new[] { file }, FolderReader.EnumerateFiles(_folder, "*.prj2", includeSubfolders: true, CancellationToken.None).ToArray());
	}

	[TestMethod]
	public void StarDotStar_ListsEveryFile_AlsoOneWithoutAnExtension()
	{
		File.WriteAllText(Path.Combine(_folder, "noext"), "n");
		File.WriteAllText(Path.Combine(_folder, "a.log"), "a");
		File.WriteAllText(Path.Combine(_folder, "foo"), "f");
		File.WriteAllText(Path.Combine(_folder, "foo.log"), "f");

		CollectionAssert.AreEqual(new[] { "a.log", "foo", "foo.log", "noext" }, FolderReader.GetOwnFiles(_folder, "*.*").Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray());
		CollectionAssert.AreEqual(new[] { "foo", "foo.log" }, FolderReader.GetOwnFiles(_folder, "foo.*").Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray());
	}

	[TestMethod]
	public void TheOwnFilesOfTheTreeIncludeTheSubfolders_ButNotAJunctionOrAFolderBehindIt()
	{
		string inner = Path.Combine(_folder, "inner");
		string outside = Path.Combine(_folder, "outside");

		_ = Directory.CreateDirectory(inner);
		_ = Directory.CreateDirectory(outside);
		File.WriteAllText(Path.Combine(_folder, "top.log"), "t");
		File.WriteAllText(Path.Combine(inner, "deep.log"), "d");
		File.WriteAllText(Path.Combine(outside, "far.log"), "f");

		string root = Path.Combine(_folder, "root");

		_ = Directory.CreateDirectory(root);
		File.WriteAllText(Path.Combine(root, "own.log"), "o");

		if (!Junctions.TryCreate(Path.Combine(root, "link"), outside))
			Assert.Inconclusive("The machine cannot make a junction.");

		try
		{
			string[] names = [.. FolderReader.GetOwnFiles(root, "*.log", includeSubfolders: true).Select(Path.GetFileName).OfType<string>()];

			CollectionAssert.AreEqual(new[] { "own.log" }, names, "The junction is not entered, so far.log is not listed.");
			CollectionAssert.AreEqual(new[] { "top.log" }, FolderReader.GetOwnFiles(_folder, "*.log").Select(Path.GetFileName).ToArray(), "A folder without a link lists as before.");
		}
		finally
		{
			Directory.Delete(Path.Combine(root, "link"));
		}
	}
}
