using Nickelony.Toolkit.RecycleBin;
using TombIDE.Core.LevelManager;

namespace TombIDE.Core.Tests.LevelManager;

/// <summary>
/// The recycle bin of Windows. The tests do not put anything into the recycle bin of the machine: they check what is refused before the shell is asked.
/// </summary>
[TestClass]
public class ShellFolderRecyclerTests
{
	private readonly ShellFolderRecycler _recycler = new();

	[TestMethod]
	public void AFailureThatIsNoIoExceptionComesBackInsideOne()
	{
		var raw = new ArgumentException("The shell refused the path.");

		IOException error = Assert.ThrowsException<IOException>(() => ShellFolderRecycler.ThrowIfNotRecycled(new RecycleResult(RecycleOutcome.Failed, Failure: raw), "item"));

		Assert.AreSame(raw, error.InnerException);
		StringAssert.Contains(error.Message, "Failed");
	}

	[TestMethod]
	public void AnIoFailureKeepsItsTypeAndTheOutcomesThatLeftTheItemInTheBinPass()
	{
		var failure = new FileNotFoundException("gone");

		Assert.AreSame(failure, Assert.ThrowsException<FileNotFoundException>(() => ShellFolderRecycler.ThrowIfNotRecycled(new RecycleResult(RecycleOutcome.Failed, Failure: failure), "item")));

		ShellFolderRecycler.ThrowIfNotRecycled(new RecycleResult(RecycleOutcome.Recycled), "item");
		ShellFolderRecycler.ThrowIfNotRecycled(new RecycleResult(RecycleOutcome.LocationUnknown), "item");
	}

	[TestMethod]
	public void AFolderThatIsNotThereIsRefused()
	{
		string missing = Path.Combine(Path.GetTempPath(), "tombide-recycler-" + Guid.NewGuid().ToString("N"));

		_ = Assert.ThrowsException<DirectoryNotFoundException>(() => _recycler.Recycle(missing));
	}

	[TestMethod]
	public void AFileThatIsNotThereIsRefused()
	{
		string missing = Path.Combine(Path.GetTempPath(), "tombide-recycler-" + Guid.NewGuid().ToString("N") + ".dll");

		_ = Assert.ThrowsException<FileNotFoundException>(() => _recycler.RecycleFile(missing));
	}

	[TestMethod]
	public void AFolderIsNotTakenForAFile()
	{
		string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "tombide-recycler-" + Guid.NewGuid().ToString("N"))).FullName;

		try
		{
			_ = Assert.ThrowsException<FileNotFoundException>(() => _recycler.RecycleFile(folder));
			Assert.IsTrue(Directory.Exists(folder));
		}
		finally
		{
			Directory.Delete(folder);
		}
	}
}
