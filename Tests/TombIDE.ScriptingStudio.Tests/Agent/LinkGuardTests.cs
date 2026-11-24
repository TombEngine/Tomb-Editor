using System.IO;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Agent;

/// <summary>
/// The final target of a path (plan phase 10; phase 9 review finding 8): a junction inside the script folder that leads out of it is outside, a path outside is outside, and a script
/// folder that is a link itself is fine.
/// </summary>
[TestClass]
public class LinkGuardTests
{
	private string _root = string.Empty;

	[TestInitialize]
	public void Initialize()
	{
		_root = Path.Combine(Path.GetTempPath(), "link-guard-" + Guid.NewGuid().ToString("N"));

		_ = Directory.CreateDirectory(Path.Combine(_root, "Script", "Sub"));
		_ = Directory.CreateDirectory(Path.Combine(_root, "Outside"));
		File.WriteAllText(Path.Combine(_root, "Script", "Sub", "a.txt"), "a");
		File.WriteAllText(Path.Combine(_root, "Outside", "b.txt"), "b");
	}

	[TestCleanup]
	public void Cleanup()
	{
		JunctionHelper.ClearDeny(Path.Combine(_root, "Script", "Denied"));
		JunctionHelper.Delete(Path.Combine(_root, "Script", "Denied"));
		JunctionHelper.Delete(Path.Combine(_root, "Script", "Link"));
		JunctionHelper.Delete(Path.Combine(_root, "Script", "Dangling"));
		JunctionHelper.Delete(Path.Combine(_root, "Alias"));

		if (Directory.Exists(_root))
			Directory.Delete(_root, recursive: true);
	}

	[TestMethod]
	public void OrdinaryPathsOfTheFolder_AreInside_EvenWhenTheyDoNotExist()
	{
		string folder = Path.Combine(_root, "Script");

		Assert.IsTrue(LinkGuard.IsInside(folder, Path.Combine(folder, "Sub", "a.txt")));
		Assert.IsTrue(LinkGuard.IsInside(folder, Path.Combine(folder, "New", "later.txt")));
		Assert.IsTrue(LinkGuard.IsInside(folder, folder));
		Assert.IsTrue(LinkGuard.IsInside(folder + Path.DirectorySeparatorChar, Path.Combine(folder, "SUB", "A.TXT")), "Case does not matter.");
	}

	[TestMethod]
	public void PathsOutsideTheFolder_AreOutside()
	{
		string folder = Path.Combine(_root, "Script");

		Assert.IsFalse(LinkGuard.IsInside(folder, Path.Combine(_root, "Outside", "b.txt")));
		Assert.IsFalse(LinkGuard.IsInside(folder, Path.Combine(folder, "..", "Outside", "b.txt")));
		Assert.IsFalse(LinkGuard.IsInside(folder, Path.Combine(_root, "Script2", "x.txt")), "A folder whose name starts like the script folder is not inside it.");
		Assert.IsFalse(LinkGuard.IsInside(folder, @"C:\Windows\win.ini"));
	}

	[TestMethod]
	public void AJunctionInsideTheFolder_ThatLeadsOut_IsOutside_AtAnyDepth()
	{
		string folder = Path.Combine(_root, "Script");

		JunctionHelper.Create(Path.Combine(folder, "Link"), Path.Combine(_root, "Outside"));

		Assert.IsFalse(LinkGuard.IsInside(folder, Path.Combine(folder, "Link", "b.txt")));
		Assert.IsFalse(LinkGuard.IsInside(folder, Path.Combine(folder, "Link")));
		Assert.IsFalse(LinkGuard.IsInside(folder, Path.Combine(folder, "Link", "New", "c.txt")), "What does not exist yet below the link would be created outside.");
		Assert.IsTrue(LinkGuard.IsInside(folder, Path.Combine(folder, "Sub", "a.txt")), "The other files of the folder are unaffected.");
	}

	[TestMethod]
	public void AScriptFolderThatIsALinkItself_IsFine_AndAJunctionBackIntoItStaysInside()
	{
		string folder = Path.Combine(_root, "Script");
		string alias = Path.Combine(_root, "Alias");

		JunctionHelper.Create(alias, folder);

		Assert.IsTrue(LinkGuard.IsInside(alias, Path.Combine(alias, "Sub", "a.txt")), "The folder is resolved too.");
		Assert.IsTrue(LinkGuard.IsInside(alias, Path.Combine(folder, "Sub", "a.txt")), "The real path of a file of the folder is inside the resolved folder.");
		Assert.IsFalse(LinkGuard.IsInside(alias, Path.Combine(_root, "Outside", "b.txt")));
	}

	[TestMethod]
	public void AJunctionWhoseReparseDataCannotBeRead_IsOutside_NotTakenForAnOrdinaryFolder()
	{
		// Phase 10 review finding 1: with a deny entry on the junction, DirectoryInfo.LinkTarget is null although Windows still follows the link.
		string folder = Path.Combine(_root, "Script");
		string link = Path.Combine(folder, "Denied");

		JunctionHelper.Create(link, Path.Combine(_root, "Outside"));
		JunctionHelper.Deny(link);

		Assert.IsFalse(LinkGuard.IsInside(folder, Path.Combine(link, "b.txt")));
		Assert.IsFalse(LinkGuard.IsInside(folder, Path.Combine(link, "New", "c.txt")));
		Assert.IsFalse(LinkGuard.IsInside(folder, link));
		Assert.IsTrue(LinkGuard.IsInside(folder, Path.Combine(folder, "Sub", "a.txt")));
	}

	[TestMethod]
	public void ADanglingJunction_IsOutside()
	{
		string folder = Path.Combine(_root, "Script");
		string target = Path.Combine(_root, "Gone");
		string link = Path.Combine(folder, "Dangling");

		_ = Directory.CreateDirectory(target);
		JunctionHelper.Create(link, target);
		Directory.Delete(target);

		Assert.IsFalse(LinkGuard.IsInside(folder, Path.Combine(link, "x.txt")));
		Assert.IsFalse(LinkGuard.IsInside(folder, link));
	}

	[TestMethod]
	public void APathThatCannotBeResolved_IsOutside_AndNeverThrows()
	{
		string folder = Path.Combine(_root, "Script");

		Assert.IsFalse(LinkGuard.IsInside(folder, Path.Combine(folder, "bad|name", "x.txt")));
		Assert.IsFalse(LinkGuard.IsInside(folder, "a\u0000b"));
	}
}
