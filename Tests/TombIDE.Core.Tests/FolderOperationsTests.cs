namespace TombIDE.Core.Tests;

/// <summary>
/// The folder operations that the services of the IDE share: the move of a folder, which also renames it in case only.
/// </summary>
[TestClass]
public class FolderOperationsTests
{
	private string _folder = string.Empty;

	[TestInitialize]
	public void Create()
	{
		_folder = Path.Combine(Path.GetTempPath(), "tombide-folderops-" + Guid.NewGuid().ToString("N"));

		_ = Directory.CreateDirectory(_folder);
	}

	[TestCleanup]
	public void Delete()
		=> Directory.Delete(_folder, recursive: true);

	[TestMethod]
	public void AFolderIsMovedToANewName()
	{
		string old = Path.Combine(_folder, "Amber");
		string renamed = Path.Combine(_folder, "Jade");

		_ = Directory.CreateDirectory(old);
		File.WriteAllText(Path.Combine(old, "a.txt"), "a");

		FolderOperations.MoveFolder(old, renamed);

		Assert.IsFalse(Directory.Exists(old));
		Assert.AreEqual("a", File.ReadAllText(Path.Combine(renamed, "a.txt")));
	}

	[TestMethod]
	public void AFolderIsRenamedWhenTheNameChangesInCaseOnly()
	{
		string old = Path.Combine(_folder, "amber halls");
		string renamed = Path.Combine(_folder, "Amber Halls");

		_ = Directory.CreateDirectory(old);
		File.WriteAllText(Path.Combine(old, "a.txt"), "a");

		FolderOperations.MoveFolder(old, renamed);

		Assert.AreEqual("Amber Halls", Directory.GetDirectories(_folder).Select(Path.GetFileName).Single(), "The folder has the new spelling.");
		Assert.AreEqual("a", File.ReadAllText(Path.Combine(renamed, "a.txt")));
		Assert.AreEqual(1, Directory.GetDirectories(_folder).Length, "No name in between is left.");
	}

	[TestMethod]
	public void ACaseOnlyRenameThatCannotStartLeavesTheFolderAsItWas()
	{
		string old = Path.Combine(_folder, "amber");

		_ = Directory.CreateDirectory(old);

		using var held = new FileStream(Path.Combine(old, "open.txt"), FileMode.Create, FileAccess.ReadWrite, FileShare.None);

		_ = Assert.ThrowsException<IOException>(() => FolderOperations.MoveFolder(old, Path.Combine(_folder, "Amber")));

		Assert.AreEqual("amber", Directory.GetDirectories(_folder).Select(Path.GetFileName).Single());
	}

	[TestMethod]
	public void AFolderThatCannotBeMovedBackStaysWhereItIs_WithoutAnError()
		=> FolderOperations.TryMoveBack(Path.Combine(_folder, "nothing-here"), Path.Combine(_folder, "origin"));

	[TestMethod]
	public void AFolderWithAReadOnlyFileIsDeleted()
	{
		string folder = Path.Combine(_folder, "Amber");
		string inner = Path.Combine(folder, "inner");

		_ = Directory.CreateDirectory(inner);
		File.WriteAllText(Path.Combine(folder, "locked.txt"), "a");
		File.WriteAllText(Path.Combine(inner, "locked-too.txt"), "b");
		File.SetAttributes(Path.Combine(folder, "locked.txt"), FileAttributes.ReadOnly);
		File.SetAttributes(Path.Combine(inner, "locked-too.txt"), FileAttributes.ReadOnly);

		FolderOperations.TryDeleteFolder(folder);

		Assert.IsFalse(Directory.Exists(folder), "A read-only file does not stop the delete.");
	}

	[TestMethod]
	public void TheContentsOfAFolderGoWithAReadOnlyFileBelow_AndTheFolderStays()
	{
		string folder = Path.Combine(_folder, "Amber");
		string inner = Path.Combine(folder, "inner");

		_ = Directory.CreateDirectory(inner);
		File.WriteAllText(Path.Combine(inner, "locked.txt"), "a");
		File.SetAttributes(Path.Combine(inner, "locked.txt"), FileAttributes.ReadOnly);

		FolderOperations.TryDeleteContents(folder);

		Assert.IsTrue(Directory.Exists(folder));
		Assert.AreEqual(0, Directory.EnumerateFileSystemEntries(folder).Count());
	}

	[TestMethod]
	public void AFolderThatIsNotThere_IsLeftAlone()
		=> FolderOperations.TryDeleteFolder(Path.Combine(_folder, "nothing-here"));
}
