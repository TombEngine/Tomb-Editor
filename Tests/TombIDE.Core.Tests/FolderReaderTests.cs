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

		string[] names = [.. FolderReader.GetOwnFiles(_folder, "*.log").Select(Path.GetFileName).Order(StringComparer.Ordinal)!];

		CollectionAssert.AreEqual(new[] { "a.log", "hidden.log" }, names);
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
			string[] names = [.. FolderReader.GetOwnFiles(root, "*.log", includeSubfolders: true).Select(Path.GetFileName)!];

			CollectionAssert.AreEqual(new[] { "own.log" }, names, "The junction is not entered, so far.log is not listed.");
			CollectionAssert.AreEqual(new[] { "top.log" }, FolderReader.GetOwnFiles(_folder, "*.log").Select(Path.GetFileName).ToArray(), "A folder without a link lists as before.");
		}
		finally
		{
			Directory.Delete(Path.Combine(root, "link"));
		}
	}
}
