using System.IO;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

/// <summary>
/// The installer deletes what earlier versions installed and this one no longer ships (plan phase 10; phase 9 visual/iris review 12): the NSIS installer copies over the old folder and
/// removes nothing by itself, so DOSBox and the ClassicScript files would stay behind after an upgrade.
/// </summary>
[TestClass]
public class InstallerRemovalTests
{
	private static string RepositoryRoot()
	{
		DirectoryInfo? directory = new(AppContext.BaseDirectory);

		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Tomb Editor.sln")))
			directory = directory.Parent;

		return directory?.FullName ?? throw new InvalidOperationException("The solution folder was not found.");
	}

	[TestMethod]
	[DataRow("RMDir /r \"$INSTDIR\\TIDE\\DOS\"")]
	[DataRow("RMDir /r \"$INSTDIR\\Resources\\ClassicScript\"")]
	[DataRow("Delete \"$INSTDIR\\TombLib.Scripting.ClassicScript.*\"")]
	[DataRow("Delete \"$INSTDIR\\TombLib.Scripting.UI.*\"")]
	public void TheInstallerRemovesWhatItNoLongerShips_BeforeItCopiesTheNewFiles(string line)
	{
		string script = File.ReadAllText(Path.Combine(RepositoryRoot(), "Installer", "install_script_x64.nsi"));
		int removal = script.IndexOf(line, StringComparison.Ordinal);
		int copy = script.IndexOf("File /r \\", StringComparison.Ordinal);

		Assert.IsTrue(removal >= 0, line + " is in the installer script.");
		Assert.IsTrue(removal < copy, "The removal runs before the files of this version are copied, so nothing that ships now is removed.");
	}

	[TestMethod]
	public void WhatTheInstallerRemoves_IsNotInTheSourcesOfThisVersion()
	{
		string root = RepositoryRoot();

		Assert.IsFalse(Directory.Exists(Path.Combine(root, "TombIDE", "TombIDE.Shared", "TIDE", "DOS")), "DOSBox is not shipped any more.");
		Assert.IsFalse(Directory.Exists(Path.Combine(root, "TombLib", "TombLib.Scripting.ClassicScript")), "The ClassicScript library is gone.");
		Assert.IsFalse(Directory.Exists(Path.Combine(root, "TombLib", "TombLib.Scripting.UI")), "The old editor library is gone.");
		Assert.IsTrue(Directory.Exists(Path.Combine(root, "TombLib", "TombLib.Scripting.IrisScript")), "Its replacement is there.");
	}
}
