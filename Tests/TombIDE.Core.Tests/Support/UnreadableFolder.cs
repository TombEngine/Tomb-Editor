using System.Security.AccessControl;
using System.Security.Principal;

namespace TombIDE.Core.Tests.Support;

/// <summary>
/// Makes a folder that the current user cannot list, with an access rule that denies listing it (no administrator rights needed; the owner can change the rule back), and
/// gives the folder its rights back when it is disposed. The folder can still be traversed, so a path in it can be checked for existence.
/// </summary>
internal sealed class UnreadableFolder : IDisposable
{
	private readonly DirectoryInfo _directory;
	private readonly FileSystemAccessRule _rule;

	private UnreadableFolder(DirectoryInfo directory, FileSystemAccessRule rule)
	{
		_directory = directory;
		_rule = rule;
	}

	/// <summary>
	/// Denies listing a folder to the current user.
	/// </summary>
	/// <param name="path">The folder.</param>
	/// <returns>The folder; dispose it to give back the right.</returns>
	public static UnreadableFolder Create(string path)
	{
		var directory = new DirectoryInfo(path);
		SecurityIdentifier user = WindowsIdentity.GetCurrent().User ?? throw new InvalidOperationException("The current user has no security identifier.");
		var rule = new FileSystemAccessRule(user, FileSystemRights.ListDirectory, AccessControlType.Deny);
		DirectorySecurity security = directory.GetAccessControl();

		security.AddAccessRule(rule);
		directory.SetAccessControl(security);

		// A test over a folder that can still be listed would pass for the wrong reason.
		try
		{
			_ = Directory.GetFileSystemEntries(path);
		}
		catch (UnauthorizedAccessException)
		{
			return new(directory, rule);
		}

		Restore(directory, rule);

		Assert.Inconclusive("The folder " + path + " can be listed although the right to list it was denied, so this file system cannot make an unreadable folder.");

		throw new InvalidOperationException();
	}

	public void Dispose()
		=> Restore(_directory, _rule);

	private static void Restore(DirectoryInfo directory, FileSystemAccessRule rule)
	{
		DirectorySecurity security = directory.GetAccessControl();

		_ = security.RemoveAccessRule(rule);
		directory.SetAccessControl(security);
	}
}
