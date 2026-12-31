using Nickelony.Toolkit.NativeIcons;
using NLog;
using System;
using System.Diagnostics;
using System.IO;

namespace TombIDE.Core.Launching;

/// <summary>
/// The files of a launcher on Windows: the facts come from the version resource of the executable, and a replacement keeps the icons that the user chose by reading the images of the icon of
/// the old launcher (every size that it has, with its alpha channel) and writing them into the new one.
/// </summary>
public sealed class WindowsLauncherFiles : ILauncherFiles
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	public string? GetOriginalFileName(string file)
		=> TryGetVersionInfo(file)?.OriginalFilename;

	/// <inheritdoc/>
	public Version? GetProductVersion(string file)
		=> TryGetVersionInfo(file)?.ProductVersion is { } text && Version.TryParse(text, out Version? version) ? version : null;

	/// <inheritdoc/>
	/// <remarks>
	/// The icons of the old launcher are read first, and then the bundled launcher with those icons in it is published beside the old one by the atomic writer, which takes the place of the old
	/// file in one replace, so the launcher of the user is never a half-written or icon-less file: a copy or an icon that fails, or a launcher that is in use, leaves the old launcher whole. A
	/// launcher whose icons cannot be read (or that has none) gets the bundled one as it is. A bundled launcher that is signed is reported (<see cref="NotSupportedException"/>), not stripped.
	/// </remarks>
	public void ReplaceKeepingIcons(string launcher, string bundled)
		=> LauncherFile.Publish(launcher, bundled, TryReadIcons(launcher));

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

	// The images of the icon of the old launcher, as the resource has them (every size, with the alpha channel). They are read before the file is replaced. A launcher that has no icon, or
	// whose icon cannot be read, gets the bundled one as it is.
	private static IconImageSet? TryReadIcons(string launcher)
	{
		try
		{
			return ExecutableIconReader.Read(launcher) is { Count: > 0 } images ? images : null;
		}
		catch (Exception exception) when (exception is InvalidDataException or ArgumentException or IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The icons of the launcher {0} could not be read; the new launcher keeps its own.", launcher);

			return null;
		}
	}
}
