using System.IO;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Agent;

/// <summary>
/// The final target of a path (plan phase 10; phase 9 review finding 8), decided by <c>LocalPath.IsFolderOrDescendantThroughLinks</c> of the library: a junction inside the script folder that leads out of it is outside, a path outside is outside, and a script
/// folder that is a link itself is fine.
/// </summary>
[TestClass]
public class ScriptFolderConfinementTests
{
	private string _root = string.Empty;

	private static bool IsInside(string folder, string path)
		=> AgentCommands.TryGetScriptFile(folder, path, out _);

	private static void AssertSamePath(string expected, string? actual, string message)
		=> Assert.IsTrue(string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase), message + " Expected " + expected + " but was " + actual + ".");

	[TestInitialize]
	public void Initialize()
	{
		_root = Path.Combine(Path.GetTempPath(), "script-confinement-" + Guid.NewGuid().ToString("N"));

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

		Assert.IsTrue(IsInside(folder, Path.Combine(folder, "Sub", "a.txt")));
		Assert.IsTrue(IsInside(folder, Path.Combine(folder, "New", "later.txt")));
		Assert.IsTrue(IsInside(folder, folder));
		Assert.IsTrue(IsInside(folder + Path.DirectorySeparatorChar, Path.Combine(folder, "SUB", "A.TXT")), "Case does not matter.");
	}

	[TestMethod]
	public void PathsOutsideTheFolder_AreOutside()
	{
		string folder = Path.Combine(_root, "Script");

		Assert.IsFalse(IsInside(folder, Path.Combine(_root, "Outside", "b.txt")));
		Assert.IsFalse(IsInside(folder, Path.Combine(folder, "..", "Outside", "b.txt")));
		Assert.IsFalse(IsInside(folder, Path.Combine(_root, "Script2", "x.txt")), "A folder whose name starts like the script folder is not inside it.");
		Assert.IsFalse(IsInside(folder, @"C:\Windows\win.ini"));
	}

	[TestMethod]
	public void AJunctionInsideTheFolder_ThatLeadsOut_IsOutside_AtAnyDepth()
	{
		string folder = Path.Combine(_root, "Script");

		JunctionHelper.Create(Path.Combine(folder, "Link"), Path.Combine(_root, "Outside"));

		Assert.IsFalse(IsInside(folder, Path.Combine(folder, "Link", "b.txt")));
		Assert.IsFalse(IsInside(folder, Path.Combine(folder, "Link")));
		Assert.IsFalse(IsInside(folder, Path.Combine(folder, "Link", "New", "c.txt")), "What does not exist yet below the link would be created outside.");
		Assert.IsTrue(IsInside(folder, Path.Combine(folder, "Sub", "a.txt")), "The other files of the folder are unaffected.");
	}

	[TestMethod]
	public void AScriptFolderThatIsALinkItself_IsFine_AndAJunctionBackIntoItStaysInside()
	{
		string folder = Path.Combine(_root, "Script");
		string alias = Path.Combine(_root, "Alias");

		JunctionHelper.Create(alias, folder);

		Assert.IsTrue(IsInside(alias, Path.Combine(alias, "Sub", "a.txt")), "The folder is resolved too.");
		Assert.IsTrue(IsInside(alias, Path.Combine(folder, "Sub", "a.txt")), "The real path of a file of the folder is inside the resolved folder.");
		Assert.IsFalse(IsInside(alias, Path.Combine(_root, "Outside", "b.txt")));
	}

	[TestMethod]
	public void AJunctionWhoseReparseDataCannotBeRead_IsOutside_NotTakenForAnOrdinaryFolder()
	{
		// Phase 10 review finding 1: with a deny entry on the junction, DirectoryInfo.LinkTarget is null although Windows still follows the link.
		string folder = Path.Combine(_root, "Script");
		string link = Path.Combine(folder, "Denied");

		JunctionHelper.Create(link, Path.Combine(_root, "Outside"));
		JunctionHelper.Deny(link);

		Assert.IsFalse(IsInside(folder, Path.Combine(link, "b.txt")));
		Assert.IsFalse(IsInside(folder, Path.Combine(link, "New", "c.txt")));
		Assert.IsFalse(IsInside(folder, link));
		Assert.IsTrue(IsInside(folder, Path.Combine(folder, "Sub", "a.txt")));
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

		Assert.IsFalse(IsInside(folder, Path.Combine(link, "x.txt")));
		Assert.IsFalse(IsInside(folder, link));
	}

	[TestMethod]
	public void APathThatCannotBeResolved_IsOutside_AndNeverThrows()
	{
		string folder = Path.Combine(_root, "Script");

		Assert.IsFalse(IsInside(folder, Path.Combine(folder, "bad|name", "x.txt")));
		Assert.IsFalse(IsInside(folder, "a\u0000b"));
	}

	[TestMethod]
	public void TheOpenPath_IsTheFinalFile_WrittenBelowTheFolderAsTheWorkspaceSpellsIt()
	{
		string folder = Path.Combine(_root, "Script");
		string alias = Path.Combine(_root, "Alias");

		JunctionHelper.Create(alias, folder);

		// A script folder on a junction: the file is the one below the real folder, and it is named with the spelling of the alias.
		Assert.IsTrue(AgentCommands.TryGetScriptFile(alias, Path.Combine(alias, "Sub", "a.txt"), out string? openPath));
		AssertSamePath(Path.Combine(alias, "Sub", "a.txt"), openPath, "The spelling of the workspace is kept.");

		Assert.IsTrue(AgentCommands.TryGetScriptFile(alias, Path.Combine(folder, "SUB", "a.txt"), out openPath));
		AssertSamePath(Path.Combine(alias, "Sub", "a.txt"), openPath, "The real spelling of the file is rebased onto the alias.");

		Assert.IsTrue(AgentCommands.TryGetScriptFile(alias, Path.Combine(alias, "New", "later.txt"), out openPath));
		AssertSamePath(Path.Combine(alias, "New", "later.txt"), openPath, "What does not exist yet is appended.");

		// A link inside the folder that leads to another place of it is followed: the file opens where it really is.
		JunctionHelper.Create(Path.Combine(folder, "Link"), Path.Combine(folder, "Sub"));

		try
		{
			Assert.IsTrue(AgentCommands.TryGetScriptFile(folder, Path.Combine(folder, "Link", "a.txt"), out openPath));
			AssertSamePath(Path.Combine(folder, "Sub", "a.txt"), openPath, "No link is left in the path.");
		}
		finally
		{
			JunctionHelper.Delete(Path.Combine(folder, "Link"));
		}

		Assert.IsTrue(AgentCommands.TryGetScriptFile(folder, Path.Combine(folder, "Sub", "..", "Sub", "a.txt"), out openPath));
		AssertSamePath(Path.Combine(folder, "Sub", "a.txt"), openPath, "The dots are gone.");

		Assert.IsFalse(AgentCommands.TryGetScriptFile(folder, Path.Combine(folder, "..", "Outside", "b.txt"), out openPath));
		Assert.IsNull(openPath);
	}
}
