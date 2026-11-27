using Nickelony.Toolkit.AtomicFiles;
using Nickelony.Toolkit.NativeIcons;
using NLog;
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;

namespace TombIDE.Core.Launching;

/// <summary>
/// The files of a launcher on Windows: the facts come from the version resource of the executable, and a replacement keeps the icons that the user chose by reading the images of the icon of
/// the old launcher (every size that it has, with its alpha channel) into one <c>.ico</c> and writing it into the new one.
/// </summary>
public sealed class WindowsLauncherFiles : ILauncherFiles
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();
	private static readonly AtomicFileWriter s_writer = new();

	/// <inheritdoc/>
	public string? GetOriginalFileName(string file)
		=> TryGetVersionInfo(file)?.OriginalFilename;

	/// <inheritdoc/>
	public Version? GetProductVersion(string file)
		=> TryGetVersionInfo(file)?.ProductVersion is { } text && Version.TryParse(text, out Version? version) ? version : null;

	/// <inheritdoc/>
	/// <remarks>
	/// The new launcher (the bundled file with the icons) is made first, in a private copy, and then published whole beside the old one by the atomic writer, which takes the place of the old
	/// file in one replace, so the launcher of the user is never a half-written or icon-less file: a copy or an icon that fails, or a launcher that is in use, leaves the old launcher whole.
	/// The icons are read before the file is replaced; a launcher whose icons cannot be read (or that has none) gets the icon of the bundled one. The private copy is the reason for the
	/// temporary file: the system writes an icon into a file by its path (IconUtilities), and the file that the writer stages is open while the writer owns it.
	/// </remarks>
	public void ReplaceKeepingIcons(string launcher, string bundled)
	{
		string? icons = TryMakeIconFile(launcher);
		string prepared = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".exe");

		try
		{
			File.Copy(bundled, prepared, overwrite: false);

			// The icon writer of the Toolkit cannot give this launcher an icon: its section headers have no room for the section that a resource of this size needs, so the
			// resource is updated by the system, as the old IDE did (IconUtilities).
			if (icons is not null)
				IconUtilities.InjectIcon(prepared, icons);

			AtomicWriteResult result = s_writer.WriteStreamAsync(
				launcher,
				async (destination, token) =>
				{
					await using var source = new FileStream(prepared, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);

					await source.CopyToAsync(destination, token).ConfigureAwait(false);
				}).GetAwaiter().GetResult();

			result.ThrowIfNotWritten(launcher);
		}
		finally
		{
			FolderOperations.TryDeleteFile(prepared, s_logger);

			if (icons is not null)
				FolderOperations.TryDeleteFile(icons, s_logger);
		}
	}

	private static FileVersionInfo? TryGetVersionInfo(string file)
	{
		try
		{
			return FileVersionInfo.GetVersionInfo(file);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return null;
		}
	}

	// The images of the icon of the old launcher, as the resource has them (every size, with the alpha channel), written into one .ico file. They are read before the file is replaced. A
	// launcher that has no icon, or whose icon cannot be read, gets the icon of the bundled one.
	private static string? TryMakeIconFile(string launcher)
	{
		string icon = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ico");

		try
		{
			if (ExecutableIconReader.Read(launcher) is not { Count: > 0 } images)
				return null;

			File.WriteAllBytes(icon, IconFileCodec.Encode(images));

			return icon;
		}
		catch (Exception exception) when (exception is InvalidDataException or ArgumentException or IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The icons of the launcher {0} could not be read; the new launcher keeps its own.", launcher);

			FolderOperations.TryDeleteFile(icon, s_logger);

			return null;
		}
	}
}
