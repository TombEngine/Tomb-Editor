using Nickelony.Toolkit.AtomicFiles;
using TombIDE.Core.Extraction;

namespace TombIDE.Core.Tests.Extraction;

/// <summary>
/// The replace of a file that another program holds is tried again after growing delays, and only while the failure says that a program holds a file.
/// </summary>
[TestClass]
public class HeldFileReplaceRetryTests
{
	// The Win32 errors as the HResult of an IOException: a program holds the file, a program holds a range of it, the replaced file could not be removed, and the file is gone.
	private const int SharingViolation = unchecked((int)0x80070020);
	private const int LockViolation = unchecked((int)0x80070021);
	private const int UnableToRemoveReplaced = unchecked((int)0x80070497);
	private const int FileNotFound = unchecked((int)0x80070002);

	private static readonly TimeSpan[] s_delays = [TimeSpan.FromMilliseconds(1), TimeSpan.FromMilliseconds(2), TimeSpan.FromMilliseconds(4)];

	[TestMethod]
	[DataRow(SharingViolation)]
	[DataRow(LockViolation)]
	[DataRow(UnableToRemoveReplaced)]
	public void AReplaceThatAProgramHoldsRunsAgainAfterEachDelay_UntilTheProgramLetsGo(int hresult)
	{
		var waits = new List<TimeSpan>();
		var retry = new HeldFileReplaceRetry(s_delays, waits.Add);
		int attempts = 0;

		retry.Run(() =>
		{
			if (++attempts < 3)
				throw new IOException("Held.", hresult);
		});

		Assert.AreEqual(3, attempts);
		CollectionAssert.AreEqual(s_delays[..2], waits, "The delays grow, in order.");
	}

	[TestMethod]
	public void AFileThatStaysHeldFailsWithTheLastFailure_AfterOneAttemptMoreThanThereAreDelays()
	{
		var waits = new List<TimeSpan>();
		var retry = new HeldFileReplaceRetry(s_delays, waits.Add);
		int attempts = 0;

		IOException failure = Assert.ThrowsException<IOException>(() => retry.Run(() => throw new IOException("Held " + ++attempts + ".", SharingViolation)));

		Assert.AreEqual(4, attempts);
		Assert.AreEqual("Held 4.", failure.Message);
		CollectionAssert.AreEqual(s_delays, waits);
	}

	[TestMethod]
	public void AnotherFailureIsNotTriedAgain()
	{
		var waits = new List<TimeSpan>();
		var retry = new HeldFileReplaceRetry(s_delays, waits.Add);
		int attempts = 0;

		_ = Assert.ThrowsException<IOException>(() => retry.Run(() =>
		{
			attempts++;

			throw new IOException("Gone.", FileNotFound);
		}));
		_ = Assert.ThrowsException<UnauthorizedAccessException>(() => retry.Run(() =>
		{
			attempts++;

			throw new UnauthorizedAccessException("No permission.");
		}));

		Assert.AreEqual(2, attempts, "Each operation ran once.");
		Assert.AreEqual(0, waits.Count);
	}

	[TestMethod]
	public void TheWrappedOperationsOfTheToolkitTryTheReplaceAgain_AndKeepTheOtherOperations()
	{
		var waits = new List<TimeSpan>();
		int replaces = 0;
		(string, string, string)? replaced = null;
		AtomicFilePrimitives inner = AtomicFilePrimitives.Default with
		{
			ReplaceFile = (staged, destination, backup) =>
			{
				if (++replaces == 1)
					throw new IOException("Held.", SharingViolation);

				replaced = (staged, destination, backup);
			}
		};

		AtomicFilePrimitives wrapped = new HeldFileReplaceRetry(s_delays, waits.Add).Wrap(inner);

		wrapped.ReplaceFile("staged", "destination", "backup");

		Assert.AreEqual(2, replaces);
		Assert.AreEqual(("staged", "destination", "backup"), replaced);
		Assert.AreEqual(1, waits.Count);
		Assert.AreSame(inner.MoveFile, wrapped.MoveFile);
		Assert.AreSame(inner.DeleteFile, wrapped.DeleteFile);
		Assert.AreSame(inner.FileExists, wrapped.FileExists);
	}
}
