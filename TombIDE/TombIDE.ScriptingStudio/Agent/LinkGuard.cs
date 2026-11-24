using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// Tells where a path really leads once symbolic links, junctions and mount points are followed (plan phase 10; phase 9 review finding 8, phase 10 review finding 1).
/// </summary>
/// <remarks>
/// <para>
/// The editor commands of the library compare the text of a path with the roots of the workspace and follow no link, so a junction or a symbolic link inside the script folder
/// (a shared project can carry one) would give an agent a way to a file outside it. The hooks of the studio ask this guard about the final target before they read or open a file.
/// </para>
/// <para>
/// The operating system does the resolving: the nearest existing part of the path is opened (with no access beyond its attributes) and the final path of the handle is read, so
/// one open resolves every kind of link, including a junction whose reparse data this process cannot read, which the managed link API reports as "no link". Whatever cannot be
/// opened or resolved counts as outside.
/// </para>
/// </remarks>
internal static class LinkGuard
{
	private const string Unresolved = "?";

	/// <summary>
	/// Tells whether the final target of a path is the folder or below it. The folder is resolved too, so a script folder that is itself a link is fine.
	/// </summary>
	/// <param name="folder">The folder.</param>
	/// <param name="path">The path to a file or a folder, which may not exist.</param>
	/// <returns><see langword="true"/> when the path leads to the folder or below it; <see langword="false"/> when it leads elsewhere or cannot be resolved.</returns>
	public static bool IsInside(string folder, string path)
	{
		string root = ResolveFinalPath(folder);
		string target = ResolveFinalPath(path);

		if (root == Unresolved || target == Unresolved)
			return false;

		root = Path.TrimEndingDirectorySeparator(root);
		target = Path.TrimEndingDirectorySeparator(target);

		return target.Equals(root, StringComparison.OrdinalIgnoreCase) || target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// Gets the full path that a path leads to when every link on the way is followed. The nearest existing part is resolved by the operating system and the parts that do not exist
	/// yet are appended to it (what is below a missing part cannot be a link).
	/// </summary>
	/// <param name="path">The path.</param>
	/// <returns>The full path of the final target, or <c>?</c> when a part cannot be opened (a dangling link, a loop, a denied access).</returns>
	public static string ResolveFinalPath(string path)
	{
		string current;

		try
		{
			current = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
		}
		catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
		{
			return Unresolved;
		}

		string suffix = string.Empty;

		while (true)
		{
			using SafeFileHandle handle = NativeMethods.CreateFile(current, 0, NativeMethods.ShareAll, IntPtr.Zero, NativeMethods.OpenExisting, NativeMethods.BackupSemantics, IntPtr.Zero);

			if (!handle.IsInvalid)
				return TryGetFinalPath(handle, out string? finalPath) ? finalPath + suffix : Unresolved;

			int error = Marshal.GetLastWin32Error();

			if (error is not (NativeMethods.ErrorFileNotFound or NativeMethods.ErrorPathNotFound))
				return Unresolved;

			// A name that is there but cannot be followed is a dangling link. A name that is not there is a part to be created later.
			if (NativeMethods.GetFileAttributes(current) != NativeMethods.InvalidFileAttributes)
				return Unresolved;

			string? parent = Path.GetDirectoryName(current);

			if (parent is null)
				return Unresolved;

			suffix = Path.DirectorySeparatorChar + Path.GetFileName(current) + suffix;
			current = parent;
		}
	}

	private static bool TryGetFinalPath(SafeFileHandle handle, out string? finalPath)
	{
		var builder = new StringBuilder(512);
		int length = NativeMethods.GetFinalPathNameByHandle(handle, builder, builder.Capacity, 0);

		if (length >= builder.Capacity)
		{
			builder.EnsureCapacity(length + 1);
			length = NativeMethods.GetFinalPathNameByHandle(handle, builder, builder.Capacity, 0);
		}

		if (length == 0 || length >= builder.Capacity)
		{
			finalPath = null;

			return false;
		}

		string result = builder.ToString();

		if (result.StartsWith(@"\?\UNC\", StringComparison.Ordinal))
			result = @"\\" + result[8..];
		else if (result.StartsWith(@"\?\", StringComparison.Ordinal))
			result = result[4..];

		finalPath = Path.TrimEndingDirectorySeparator(result);

		return true;
	}

	private static class NativeMethods
	{
		public const int ErrorFileNotFound = 2;
		public const int ErrorPathNotFound = 3;
		public const uint BackupSemantics = 0x02000000;
		public const uint InvalidFileAttributes = 0xFFFFFFFF;
		public const uint OpenExisting = 3;
		public const uint ShareAll = 7;

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		public static extern SafeFileHandle CreateFile(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flags, IntPtr template);

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		public static extern int GetFinalPathNameByHandle(SafeFileHandle file, StringBuilder path, int pathLength, uint flags);

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		public static extern uint GetFileAttributes(string fileName);
	}
}
