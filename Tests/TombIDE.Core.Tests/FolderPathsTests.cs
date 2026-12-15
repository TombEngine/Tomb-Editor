namespace TombIDE.Core.Tests;

/// <summary>
/// The rule of the IDE for telling paths apart (plan step 3.1, over <c>LocalPath</c> of the Toolkit): paths are full and without a trailing separator, and compared without regard to case.
/// </summary>
[TestClass]
public class FolderPathsTests
{
	[TestMethod]
	[DataRow(@"C:\Projects\Amber\", @"C:\Projects\Amber")]
	[DataRow(@"c:\projects\amber", @"c:\projects\amber")]
	[DataRow(@"C:\Projects\Other\..\Amber", @"C:\Projects\Amber")]
	[DataRow("C:/Projects/Amber", @"C:\Projects\Amber")]
	public void TwoSpellingsOfOneFolderAreTheSame(string left, string right)
	{
		Assert.IsTrue(FolderPaths.IsSame(left, right));
		Assert.IsTrue(FolderPaths.IsSame(right, left));
	}

	[TestMethod]
	public void FoldersThatDifferAreNotTheSame()
	{
		Assert.IsFalse(FolderPaths.IsSame(@"C:\Projects\Amber", @"C:\Projects\Amber2"));
		Assert.IsFalse(FolderPaths.IsSame(@"C:\Projects\Amber", @"C:\Projects"));
	}

	[TestMethod]
	public void ARelativePathIsRelativeToTheCurrentFolder()
		=> Assert.IsTrue(FolderPaths.IsSame("Amber", Path.Combine(Directory.GetCurrentDirectory(), "Amber")));

	[TestMethod]
	public void TextThatIsNotAPathIsComparedAsText()
	{
		Assert.IsTrue(FolderPaths.IsSame("C:\\a:b", "c:\\A:B"));
		Assert.IsFalse(FolderPaths.IsSame("C:\\a:b", "C:\\a:c"));
	}

	[TestMethod]
	[DataRow(@"C:\Projects\Amber", @"C:\Projects\Amber", true)]
	[DataRow(@"C:\Projects\Amber\Levels\One", @"C:\Projects\Amber", true)]
	[DataRow(@"c:\projects\AMBER\levels", @"C:\Projects\Amber\", true)]
	[DataRow(@"C:\Projects\Amber\..x", @"C:\Projects\Amber", true)]
	[DataRow(@"C:\Projects\Amber2", @"C:\Projects\Amber", false)]
	[DataRow(@"C:\Projects", @"C:\Projects\Amber", false)]
	[DataRow(@"C:\Projects\Amber\..\Other", @"C:\Projects\Amber", false)]
	[DataRow(@"D:\Projects\Amber", @"C:\Projects\Amber", false)]
	public void APathIsInsideAFolderOrIsIt(string path, string folder, bool expected)
		=> Assert.AreEqual(expected, FolderPaths.IsSameOrInside(path, folder));

	[TestMethod]
	public void TheRootOfADriveAndTheRootOfAShareHoldWhatIsBelowThem()
	{
		Assert.IsTrue(FolderPaths.IsSameOrInside(@"C:\Projects\Amber", @"C:\"));
		Assert.IsTrue(FolderPaths.IsSameOrInside(@"C:\", @"C:\"));
		Assert.IsTrue(FolderPaths.IsSameOrInside(@"\\server\share\target\a.txt", @"\\server\share"));
		Assert.IsFalse(FolderPaths.IsSameOrInside(@"\\server\share2\a.txt", @"\\server\share"));
	}

	[TestMethod]
	[DataRow("", @"C:\Projects")]
	[DataRow(@"C:\Projects\Amber:b", @"C:\Projects")]
	[DataRow(@"C:\Projects\Amber", "")]
	public void AStringThatIsNotAPathIsInsideNothingAndHoldsNothing(string path, string folder)
		=> Assert.IsFalse(FolderPaths.IsSameOrInside(path, folder));

	[TestMethod]
	public void ANormalizedPathHasNoTrailingSeparatorExceptOnTheRootOfADrive()
	{
		Assert.AreEqual(@"C:\Projects\Amber", FolderPaths.Normalize(@"C:\Projects\Amber\"));
		Assert.AreEqual(@"C:\", FolderPaths.Normalize(@"C:\"));
	}
}
