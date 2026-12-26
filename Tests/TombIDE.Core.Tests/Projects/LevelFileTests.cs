using TombIDE.Core.Projects;

namespace TombIDE.Core.Tests.Projects;

/// <summary>
/// The <c>.trlvl</c> file of a level: written whole in the form of the older releases, replaced in one step, and read back.
/// </summary>
[TestClass]
public class LevelFileTests
{
	private string _folder = string.Empty;

	[TestInitialize]
	public void Create()
	{
		_folder = Path.Combine(Path.GetTempPath(), "tombide-levelfile-" + Guid.NewGuid().ToString("N"));

		_ = Directory.CreateDirectory(_folder);
	}

	[TestCleanup]
	public void Delete()
		=> Directory.Delete(_folder, recursive: true);

	[TestMethod]
	public void AWrittenFileReadsBack_WithoutAByteOrderMark_AndLeavesNothingBesideIt()
	{
		string path = Path.Combine(_folder, "project.trlvl");

		LevelFile.Write(path, "Moss Garden", "Main.prj2");

		LevelFile read = LevelFile.Read(path);
		byte[] bytes = File.ReadAllBytes(path);

		Assert.AreEqual("Moss Garden", read.Name);
		Assert.AreEqual("Main.prj2", read.StartupFile);
		Assert.AreNotEqual(0xEF, bytes[0], "The file has no byte order mark, as the older releases write it.");
		Assert.AreEqual("<?xml", System.Text.Encoding.UTF8.GetString(bytes, 0, 5));
		CollectionAssert.AreEqual(new[] { "project.trlvl" }, Directory.EnumerateFileSystemEntries(_folder).Select(Path.GetFileName).ToArray(), "No staged file stays.");
	}

	[TestMethod]
	public void AFileThatIsThereIsReplaced()
	{
		string path = Path.Combine(_folder, "project.trlvl");

		File.WriteAllText(path, "old and longer than the new content, which must not leave a tail behind it ".PadRight(4000, '.'));

		LevelFile.Write(path, "Amber", null);

		LevelFile read = LevelFile.Read(path);

		Assert.AreEqual("Amber", read.Name);
		Assert.IsNull(read.StartupFile);
	}

	[TestMethod]
	public void AWriteIntoAFolderThatIsNotThere_IsAnIoError()
		=> _ = Assert.ThrowsException<DirectoryNotFoundException>(() => LevelFile.Write(Path.Combine(_folder, "nothing", "project.trlvl"), "Amber", null));
}
