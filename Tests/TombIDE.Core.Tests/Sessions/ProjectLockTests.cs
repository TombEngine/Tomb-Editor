using System.Diagnostics;
using TombIDE.Core.Sessions;

namespace TombIDE.Core.Tests.Sessions;

/// <summary>
/// The lock of a project folder (plan step 4.4): two processes cannot update one project at once, the second one is told who has it, and a process that dies lets go.
/// </summary>
[TestClass]
public class ProjectLockTests
{
	private readonly ProjectLockService _service = new();

	private string _root = null!;

	[TestInitialize]
	public void CreateFolder()
		=> _root = Directory.CreateTempSubdirectory("tide-lock-").FullName;

	[TestCleanup]
	public void DeleteFolder()
		=> Directory.Delete(_root, recursive: true);

	[TestMethod]
	public void TheLockIsAFileInTheStateFolderThatNamesTheHolder()
	{
		ProjectLockResult result = _service.TryAcquire(_root);

		Assert.AreEqual(ProjectLockStatus.Acquired, result.Status);
		Assert.IsNotNull(result.Lock);
		Assert.AreEqual(Path.Combine(_root, ".tide", "project.lock"), result.Lock.Path);
		Assert.IsTrue(File.Exists(result.Lock.Path));
		Assert.AreEqual(Environment.ProcessId, result.Lock.Info.ProcessId);
		Assert.AreEqual(Environment.MachineName, result.Lock.Info.MachineName);
		Assert.IsTrue(result.Lock.IsHeld);

		result.Lock.Dispose();
	}

	[TestMethod]
	public void ASecondHolderIsRefusedAndToldWhoHasTheProject()
	{
		using ProjectLock first = _service.TryAcquire(_root).Lock ?? throw new AssertFailedException("The first lock was not acquired.");

		ProjectLockResult second = _service.TryAcquire(_root);

		Assert.AreEqual(ProjectLockStatus.HeldByOther, second.Status);
		Assert.IsNull(second.Lock);
		Assert.IsNotNull(second.Holder);
		Assert.AreEqual(Environment.ProcessId, second.Holder.ProcessId);
		Assert.AreEqual(first.Info.StartedUtc, second.Holder.StartedUtc);
		StringAssert.Contains(second.Holder.ToString(), Environment.MachineName);
	}

	[TestMethod]
	public void ReleasingTheLockDeletesTheFileAndLetsAnotherHolderIn()
	{
		ProjectLock first = _service.TryAcquire(_root).Lock ?? throw new AssertFailedException("The first lock was not acquired.");
		string file = first.Path;

		first.Dispose();
		first.Dispose();

		Assert.IsFalse(first.IsHeld);
		Assert.IsFalse(File.Exists(file));

		ProjectLockResult again = _service.TryAcquire(_root);

		Assert.AreEqual(ProjectLockStatus.Acquired, again.Status);

		again.Lock?.Dispose();
	}

	[TestMethod]
	public void AProjectFolderThatCannotHoldTheLockFileIsUnavailableAndNotRefused()
	{
		// The state folder is a file: nothing can be locked here, which is no reason to keep the project from opening.
		File.WriteAllText(Path.Combine(_root, ".tide"), "not a folder");

		ProjectLockResult result = _service.TryAcquire(_root);

		Assert.AreEqual(ProjectLockStatus.Unavailable, result.Status);
		Assert.IsNull(result.Lock);
		Assert.IsFalse(string.IsNullOrEmpty(result.Problem));
	}

	[TestMethod]
	public void AnotherProcessHoldsTheProjectUntilItIsGone()
	{
		string file = Path.Combine(_root, ".tide", "project.lock");

		_ = Directory.CreateDirectory(Path.GetDirectoryName(file) ?? _root);

		// A separate process opens the lock file the way that the lock does and waits.
		string script = "$s = [System.IO.File]::Open('" + file.Replace("'", "''", StringComparison.Ordinal) + "', 'OpenOrCreate', 'ReadWrite', 'Read'); [Console]::Out.WriteLine('ready'); [Console]::Out.Flush(); Start-Sleep -Seconds 120";

		using var process = new Process
		{
			StartInfo = new ProcessStartInfo("powershell.exe")
			{
				UseShellExecute = false,
				CreateNoWindow = true,
				RedirectStandardOutput = true,
				ArgumentList = { "-NoProfile", "-NonInteractive", "-Command", script }
			}
		};

		_ = process.Start();

		try
		{
			Task<string?> ready = process.StandardOutput.ReadLineAsync();

			Assert.IsTrue(ready.Wait(TimeSpan.FromSeconds(60)), "The other process did not start.");
			Assert.AreEqual("ready", ready.Result);

			ProjectLockResult held = _service.TryAcquire(_root);

			Assert.AreEqual(ProjectLockStatus.HeldByOther, held.Status, "A lock that another process holds refuses this one.");

			// A process that is killed lets go of the file with its handles: the lock goes with the process, and nothing has to clean up after it.
			process.Kill(entireProcessTree: true);
			Assert.IsTrue(process.WaitForExit(TimeSpan.FromSeconds(30)));

			ProjectLockResult free = _service.TryAcquire(_root);

			Assert.AreEqual(ProjectLockStatus.Acquired, free.Status, "The file that the dead process left behind is not a lock.");

			free.Lock?.Dispose();
		}
		finally
		{
			if (!process.HasExited)
				process.Kill(entireProcessTree: true);
		}
	}
}
