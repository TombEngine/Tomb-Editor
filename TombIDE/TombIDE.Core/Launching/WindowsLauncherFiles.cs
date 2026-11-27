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

	/// <inheritdoc/>
	public string? GetOriginalFileName(string file)
		=> TryGetVersionInfo(file)?.OriginalFilename;

	/// <inheritdoc/>
	public Version? GetProductVersion(string file)
		=> TryGetVersionInfo(file)?.ProductVersion is { } text && Version.TryParse(text, out Version? version) ? version : null;

	/// <inheritdoc/>
	/// <remarks>
	/// The new launcher is made beside the old one (the bundled file and the icons) and then takes its place in one rename, so the launcher of the user is never a half-written or
	/// icon-less file: a copy or an icon that fails, or a launcher that is in use, leaves the old launcher whole. The icons are read before the file is replaced; a launcher whose icons
	/// cannot be read (or that has none) gets the icon of the bundled one.
	/// </remarks>
	public void ReplaceKeepingIcons(string launcher, string bundled)
	{
		string? icons = TryMakeIconFile(launcher);
		string staged = launcher + "." + Path.GetRandomFileName() + ".new";

		try
		{
			File.Copy(bundled, staged, overwrite: false);

			// The icon writer of the Toolkit cannot give this launcher an icon: its section headers have no room for the section that a resource of this size needs, so the
			// resource is updated by the system, as the old IDE did (IconUtilities).
			if (icons is not null)
				IconUtilities.InjectIcon(staged, icons);

			File.Move(staged, launcher, overwrite: true);
		}
		finally
		{
			TryDelete(staged);

			if (icons is not null)
				TryDelete(icons);
		}
	}

	private static void TryDelete(string file)
	{
		try
		{
			File.Delete(file);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The temporary file {0} of a launcher update could not be deleted.", file);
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

			TryDelete(icon);

			return null;
		}
	}
}
