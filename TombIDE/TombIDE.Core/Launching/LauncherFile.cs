using Nickelony.Toolkit.AtomicFiles;
using Nickelony.Toolkit.NativeIcons;
using System;
using System.IO;

namespace TombIDE.Core.Launching;

/// <summary>
/// Makes a launcher file: the bundled launcher, with the application icon that it should carry, published whole at its place. The icon goes into the bytes of the bundled launcher before
/// they are staged, so the file at the destination is either the old one or the finished new one, never a launcher without its icon.
/// </summary>
internal static class LauncherFile
{
	private static readonly AtomicFileWriter s_writer = new();

	/// <summary>
	/// Publishes the bundled launcher at <paramref name="launcher"/> in one atomic replace.
	/// </summary>
	/// <param name="launcher">The path of the launcher; an existing file is replaced, and is left whole if the write fails.</param>
	/// <param name="bundled">The path of the bundled launcher.</param>
	/// <param name="icon">The icon to write into the launcher, or <see langword="null"/> to publish the bundled launcher as it is.</param>
	/// <remarks>
	/// A launcher that is signed is not changed to take the icon: the icon writer refuses it (<see cref="NotSupportedException"/> that names the signature), and the caller reports that.
	/// The bundled launcher is not signed.
	/// </remarks>
	public static void Publish(string launcher, string bundled, IconImageSet? icon)
	{
		byte[] content = File.ReadAllBytes(bundled);

		if (icon is not null)
			content = ExecutableIconWriter.Replace(content, icon);

		s_writer.WriteAsync(launcher, content).GetAwaiter().GetResult().ThrowIfNotWritten(launcher);
	}
}
