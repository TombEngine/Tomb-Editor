using Nickelony.Toolkit.RecycleBin;
using System.IO;
using System.Runtime.ExceptionServices;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// The recycle bin of Windows, through <see cref="ShellRecycleBin"/> of the Toolkit: no user interface at all, and an item that the shell would delete for good instead of recycling it (a
/// network share, a drive without a recycle bin, an item too large for it) is not deleted: an <see cref="IOException"/> says why. What the user sees is the business of the user interface.
/// </summary>
public sealed class ShellFolderRecycler : IFolderRecycler
{
	/// <inheritdoc/>
	public void Recycle(string folder)
	{
		string path = Path.GetFullPath(folder);

		if (!Directory.Exists(path))
			throw new DirectoryNotFoundException("The folder " + path + " is not there.");

		RecycleOrThrow(path);
	}

	/// <inheritdoc/>
	public void RecycleFile(string file)
	{
		string path = Path.GetFullPath(file);

		if (!File.Exists(path))
			throw new FileNotFoundException("The file " + path + " is not there.", path);

		RecycleOrThrow(path);
	}

	// A refusal or a failure leaves the item where it was, and the callers read it as an IOException. An item that left its place without a readable place in the bin
	// (LocationUnknown) is most likely in the bin, so it counts as recycled.
	private static void RecycleOrThrow(string path)
		=> ThrowIfNotRecycled(ShellRecycleBin.Recycle(path), path);

	// The failure of a result can be the raw error of the shell (a COMException, an ArgumentException), which is no IOException, so it goes inside one.
	internal static void ThrowIfNotRecycled(RecycleResult result, string path)
	{
		if (result.Outcome is RecycleOutcome.Recycled or RecycleOutcome.LocationUnknown)
			return;

		if (result.Failure is IOException failure)
			ExceptionDispatchInfo.Capture(failure).Throw();

		throw new IOException("The item " + path + " could not be sent to the recycle bin (" + result.Outcome + ").", result.Failure);
	}
}
