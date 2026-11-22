using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.State;

namespace TombLib.Scripting.Tests.State;

[TestClass]
public class ProjectStateFolderTests
{
	private const string ProjectRoot = @"C:\Projects\Level";

	private static readonly LocalPathComparisonPolicy s_ignoreCase = LocalPathComparisonPolicy.CaseInsensitive;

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
	public void IsStateFolderName_ExactName_IgnoringCase_ReturnsTrue(string name)
		=> Assert.IsTrue(ProjectStateFolder.IsStateFolderName(name, s_ignoreCase));

	[TestMethod]
	[DataRow(".tidex")]
	[DataRow("tide")]
	[DataRow(".tide.txt")]
	[DataRow("")]
	[DataRow(".tid")]
	public void IsStateFolderName_OtherName_ReturnsFalse(string name)
		=> Assert.IsFalse(ProjectStateFolder.IsStateFolderName(name, s_ignoreCase));

	[TestMethod]
	public void IsStateFolderName_CaseSensitivePolicy_DistinguishesCase()
	{
		Assert.IsTrue(ProjectStateFolder.IsStateFolderName(".tide", LocalPathComparisonPolicy.CaseSensitive));
		Assert.IsFalse(ProjectStateFolder.IsStateFolderName(".TIDE", LocalPathComparisonPolicy.CaseSensitive));
	}

	[TestMethod]
	[DataRow(".tide")]
	[DataRow(@".TIDE\state\tabs.json")]
	[DataRow(".tide/state/tabs.json")]
	[DataRow(@"C:\Projects\Level\.tide")]
	[DataRow(@"C:\Projects\Level\.tide\settings.json")]
	[DataRow(@"Scripts\.tide\state")]
	public void IsStatePath_PathInsideTheStateFolder_ReturnsTrue(string path)
		=> Assert.IsTrue(ProjectStateFolder.IsStatePath(path, s_ignoreCase));

	[TestMethod]
	[DataRow(".tidex")]
	[DataRow("tide")]
	[DataRow(".tide.txt")]
	[DataRow(@"C:\Projects\Level\.tide.txt")]
	[DataRow(@"C:\Projects\Level\tide\a.txt")]
	[DataRow(@"Scripts\.tidex\a.txt")]
	[DataRow("")]
	public void IsStatePath_OtherPath_ReturnsFalse(string path)
		=> Assert.IsFalse(ProjectStateFolder.IsStatePath(path, s_ignoreCase));

	[TestMethod]
	public void IsStatePath_CaseSensitivePolicy_DistinguishesCase()
	{
		Assert.IsTrue(ProjectStateFolder.IsStatePath(@"a\.tide\b", LocalPathComparisonPolicy.CaseSensitive));
		Assert.IsFalse(ProjectStateFolder.IsStatePath(@"a\.TIDE\b", LocalPathComparisonPolicy.CaseSensitive));
	}

	[TestMethod]
	[DataRow(@"C:\Projects\Level\.tide")]
	[DataRow(@"C:\Projects\Level\.TIDE")]
	[DataRow(@"C:\Projects\Level\.tide\state\tabs.json")]
	[DataRow(@"C:\Projects\Level\.TIDE\settings.json")]
	[DataRow(@"c:\projects\level\.tide\state")]
	public void IsStatePath_WithRoot_StateFolderOfTheProject_ReturnsTrue(string path)
		=> Assert.IsTrue(ProjectStateFolder.IsStatePath(path, ProjectRoot, s_ignoreCase));

	[TestMethod]
	[DataRow(@"C:\Projects\Level")]
	[DataRow(@"C:\Projects\Level\.tidex")]
	[DataRow(@"C:\Projects\Level\.tide.txt")]
	[DataRow(@"C:\Projects\Level\tide\a.txt")]
	[DataRow(@"C:\Projects\Level\Scripts\.tide\a.txt")]
	[DataRow(@"C:\Projects\Other\.tide")]
	[DataRow(@"C:\Projects\LevelX\.tide")]
	[DataRow(@"D:\Projects\Level\.tide")]
	[DataRow(".tide")]
	public void IsStatePath_WithRoot_NotTheStateFolderOfTheProject_ReturnsFalse(string path)
		=> Assert.IsFalse(ProjectStateFolder.IsStatePath(path, ProjectRoot, s_ignoreCase));
}
