using TombLib.Scripting.State;

namespace TombLib.Scripting.Tests.State;

[TestClass]
public class ProjectStateFolderTests
{
	private const string ProjectRoot = @"C:\Projects\Level";

	[TestMethod]
	public void Name_IsLowercaseTide()
		=> Assert.AreEqual(".tide", ProjectStateFolder.Name);

	[TestMethod]
	public void GetPath_CombinesTheRootWithTheName()
		=> Assert.AreEqual(@"C:\Projects\Level\.tide", ProjectStateFolder.GetPath(ProjectRoot));

	[TestMethod]
	[DataRow(".tide")]
	[DataRow(".TIDE")]
	[DataRow(".Tide")]
	public void IsName_ExactName_IgnoringCase_ReturnsTrue(string name)
		=> Assert.IsTrue(ProjectStateFolder.IsName(name));

	[TestMethod]
	[DataRow(".tidex")]
	[DataRow("tide")]
	[DataRow(".tide.txt")]
	[DataRow("")]
	[DataRow(".tid")]
	public void IsName_OtherName_ReturnsFalse(string name)
		=> Assert.IsFalse(ProjectStateFolder.IsName(name));

	[TestMethod]
	[DataRow(".tide")]
	[DataRow(@".TIDE\state\tabs.json")]
	[DataRow(".tide/state/tabs.json")]
	[DataRow(@".Tide\settings.json")]
	[DataRow(@"Scripts\.tide\state")]
	[DataRow("Scripts/.tide/state")]
	[DataRow(@"a\b\.TIDE")]
	[DataRow(@"a\.tide\b\.tide\c.txt")]
	public void IsExcludedRelativePath_AnySegmentIsTheStateFolder_ReturnsTrue(string relativePath)
		=> Assert.IsTrue(ProjectStateFolder.IsExcludedRelativePath(relativePath));

	[TestMethod]
	[DataRow(".tidex")]
	[DataRow("tide")]
	[DataRow(".tide.txt")]
	[DataRow(@"Scripts\.tidex\a.txt")]
	[DataRow(@"Scripts\tide\a.txt")]
	[DataRow(@"Scripts\a.tide")]
	[DataRow("")]
	public void IsExcludedRelativePath_OtherPath_ReturnsFalse(string relativePath)
		=> Assert.IsFalse(ProjectStateFolder.IsExcludedRelativePath(relativePath));

	[TestMethod]
	[DataRow(@"C:\Projects\Level\.tide")]
	[DataRow(@"C:\.tide\settings.json")]
	[DataRow(@"\.tide")]
	[DataRow(@"C:.tide")]
	[DataRow("/a/b")]
	public void IsExcludedRelativePath_RootedPath_Throws(string rooted)
		=> Assert.ThrowsException<ArgumentException>(() => ProjectStateFolder.IsExcludedRelativePath(rooted));

	[TestMethod]
	[DataRow(@"C:\Projects\Level\.tide")]
	[DataRow(@"C:\Projects\Level\.TIDE")]
	[DataRow(@"C:\Projects\Level\.tide\state\tabs.json")]
	[DataRow(@"C:\Projects\Level\.TIDE\settings.json")]
	[DataRow(@"c:\projects\level\.tide\state")]
	[DataRow(@"C:\Projects\Level\Scripts\.tide\a.txt")]
	[DataRow(@"C:\Projects\Level\Scripts\Includes\.Tide")]
	[DataRow(@"C:\Projects\Level\Scripts\.tide\deep\.tide\a.txt")]
	[DataRow("C:/Projects/Level/.tide/state")]
	public void IsInStateFolder_StateFolderBelowTheRoot_ReturnsTrue(string path)
		=> Assert.IsTrue(ProjectStateFolder.IsInStateFolder(path, ProjectRoot));

	[TestMethod]
	[DataRow(@"C:\Projects\Level")]
	[DataRow(@"C:\Projects\Level\")]
	[DataRow(@"C:\Projects\Level\.tidex")]
	[DataRow(@"C:\Projects\Level\.tide.txt")]
	[DataRow(@"C:\Projects\Level\tide\a.txt")]
	[DataRow(@"C:\Projects\Level\Scripts\Script.txt")]
	[DataRow(@"C:\Projects\Other\.tide")]
	[DataRow(@"C:\Projects\LevelX\.tide")]
	[DataRow(@"D:\Projects\Level\.tide")]
	[DataRow(@"C:\Projects\.tide")]
	[DataRow(".tide")]
	[DataRow(@"Scripts\.tide")]
	public void IsInStateFolder_OutsideTheRootOrNotAStateFolder_ReturnsFalse(string path)
		=> Assert.IsFalse(ProjectStateFolder.IsInStateFolder(path, ProjectRoot));

	[TestMethod]
	[DataRow(@"C:\Users\me\.tide\Level\Scripts\Script.txt")]
	[DataRow(@"C:\Users\me\.TIDE\Level\a.lua")]
	[DataRow(@"C:\Users\me\.tide\Level")]
	public void IsInStateFolder_ProjectStoredUnderAFolderNamedTide_KeepsItsFiles(string path)
		=> Assert.IsFalse(ProjectStateFolder.IsInStateFolder(path, @"C:\Users\me\.tide\Level"));

	[TestMethod]
	public void IsInStateFolder_ProjectStoredUnderAFolderNamedTide_StillExcludesItsOwnStateFolder()
		=> Assert.IsTrue(ProjectStateFolder.IsInStateFolder(@"C:\Users\me\.tide\Level\.tide\state", @"C:\Users\me\.tide\Level"));
}
