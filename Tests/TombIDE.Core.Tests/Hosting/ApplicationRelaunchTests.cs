using System.Diagnostics;
using TombIDE.Core.Hosting;

namespace TombIDE.Core.Tests.Hosting;

/// <summary>
/// The relaunch of the IDE (plan step 4.8, ported from the tests of the old IDE): the new process is told which process to wait for and which configuration to use, and it
/// waits only for the process that it was told to.
/// </summary>
[TestClass]
public class ApplicationRelaunchTests
{
	private const string Executable = @"C:\Program Files\TombIDE\TombIDE.Wpf.exe";

	[TestMethod]
	public void TheStartInfoHasTheArgumentsAsAListSoPathsNeedNoQuoting()
	{
		ProcessStartInfo info = ApplicationRelaunch.CreateStartInfo(Executable, @"C:\My Projects\Game\", 4242);

		Assert.AreEqual(Executable, info.FileName);
		Assert.AreEqual(@"C:\Program Files\TombIDE", info.WorkingDirectory);
		Assert.IsFalse(info.UseShellExecute);
		CollectionAssert.AreEqual(new[] { "--wait-for-exit", "4242", @"C:\My Projects\Game\" }, info.ArgumentList.ToArray());
	}

	[TestMethod]
	public void ARelaunchWithoutAProjectShowsTheStartPages()
	{
		ProcessStartInfo info = ApplicationRelaunch.CreateStartInfo(Executable, null, 1);

		CollectionAssert.AreEqual(new[] { "--wait-for-exit", "1" }, info.ArgumentList.ToArray());
	}

	[TestMethod]
	public void TheConfigurationFolderOfThisProcessIsHandedOn()
	{
		DateTime start = new(2026, 11, 27, 9, 0, 0, DateTimeKind.Utc);

		ProcessStartInfo info = ApplicationRelaunch.CreateStartInfo(Executable, "game.trproj", 7, start, @"C:\Config Folder");
		CommandLineOptions parsed = CommandLineOptions.Parse(info.ArgumentList.ToArray());

		Assert.AreEqual(new ProcessToWaitFor(7, start), parsed.WaitFor);
		Assert.AreEqual(@"C:\Config Folder", parsed.ConfigDirectory);
		CollectionAssert.AreEqual(new[] { "game.trproj" }, parsed.Files.ToArray());
	}

	[TestMethod]
	public void ANormalStartWaitsForNobody()
	{
		bool answer = ApplicationRelaunch.WaitForPredecessor(null, TimeSpan.FromSeconds(7), (_, _, _) => throw new AssertFailedException("A normal start waits for nobody."));

		Assert.IsTrue(answer);
	}

	[TestMethod]
	public void ARelaunchWaitsForTheProcessItNamesForTheTimeItWasGiven()
	{
		var waited = new List<(int Id, DateTime? Start, TimeSpan Timeout)>();
		DateTime start = new(2026, 11, 27, 9, 0, 0, DateTimeKind.Utc);

		bool exited = ApplicationRelaunch.WaitForPredecessor(new ProcessToWaitFor(4242, start), TimeSpan.FromSeconds(7), (id, started, timeout) =>
		{
			waited.Add((id, started, timeout));

			return false;
		});

		Assert.IsFalse(exited, "The time ran out.");
		CollectionAssert.AreEqual(new (int, DateTime?, TimeSpan)[] { (4242, start, TimeSpan.FromSeconds(7)) }, waited);
	}

	[TestMethod]
	public void AProcessThatDoesNotExistCountsAsExited()
	{
		Assert.IsTrue(ApplicationRelaunch.WaitForPredecessor(new ProcessToWaitFor(int.MaxValue - 1, null), TimeSpan.FromSeconds(1)));
	}

	[TestMethod]
	public void AProcessThatStartedAtAnotherTimeIsAnotherProcessAndIsNotWaitedFor()
	{
		using Process current = Process.GetCurrentProcess();

		// The id is ours, the start time is not: the id was reused, and the test process (which does not end) must not be waited for.
		DateTime wrongStart = current.StartTime.ToUniversalTime().AddHours(-5);

		Assert.IsTrue(ApplicationRelaunch.WaitForPredecessor(new ProcessToWaitFor(current.Id, wrongStart), TimeSpan.FromSeconds(30)));
	}

	[TestMethod]
	public void ARealProcessThatEndsReleasesTheWait()
	{
		using Process child = Process.Start(new ProcessStartInfo("cmd.exe") { UseShellExecute = false, CreateNoWindow = true, ArgumentList = { "/c", "ping -n 2 127.0.0.1 > nul" } })!;

		Assert.IsTrue(ApplicationRelaunch.WaitForPredecessor(new ProcessToWaitFor(child.Id, child.StartTime.ToUniversalTime()), TimeSpan.FromSeconds(30)));
		Assert.IsTrue(child.WaitForExit(TimeSpan.FromSeconds(5)));
	}

	[TestMethod]
	public void StartingWithNoStartInfoStartsNothing()
	{
		Assert.IsFalse(ApplicationRelaunch.Start(null, _ => throw new AssertFailedException("Nothing to start.")));
	}

	[TestMethod]
	public void StartingHandsTheStartInfoToTheStarter()
	{
		ProcessStartInfo info = ApplicationRelaunch.CreateStartInfo(Executable, null, 1);
		ProcessStartInfo? started = null;

		bool result = ApplicationRelaunch.Start(info, startInfo =>
		{
			started = startInfo;

			return new object();
		});

		Assert.IsTrue(result);
		Assert.AreSame(info, started);
		Assert.IsFalse(ApplicationRelaunch.Start(info, _ => null), "A starter that gives no process did not start one.");
	}
}
