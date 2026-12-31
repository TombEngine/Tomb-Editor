using TombIDE.Core.Processes;
using TombLib.Utils;

namespace TombIDE.Core.Tests.Processes;

/// <summary>
/// The shell helper that Core and the Scripting Studio share (<see cref="ShellLauncher"/>): the command line that makes Explorer select a file, and a program that cannot be started. Nothing
/// is shown.
/// </summary>
[TestClass]
public class ShellLauncherTests
{
	[TestMethod]
	public void ExplorerIsGivenOneSelectArgumentWithTheQuotesAroundThePathOnly()
	{
		string path = @"C:\Games\Amber Halls\Amber Halls.trproj.v1.bak";

		Assert.AreEqual("/select,\"" + path + "\"", ShellLauncher.GetRevealArguments(path));
	}

	[TestMethod]
	public void ARelativePathIsMadeFullBeforeExplorerGetsIt()
		=> Assert.AreEqual("/select,\"" + Path.GetFullPath("backup file.bak") + "\"", ShellLauncher.GetRevealArguments("backup file.bak"));

	[TestMethod]
	public void AProgramThatIsNotThereIsAProcessStartException()
	{
		string missing = Path.Combine(Path.GetTempPath(), "no-such-program-" + Guid.NewGuid().ToString("N") + ".exe");

		ProcessStartException exception = Assert.ThrowsException<ProcessStartException>(() => new ProgramStarter().Start(missing, []));

		Assert.AreEqual(missing, exception.FileName);
	}
}
