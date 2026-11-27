using FreeImageAPI;
using NLog;
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace TombIDE.Core.Launching;

/// <summary>
/// The files of a launcher on Windows: the facts come from the version resource of the executable, and a replacement keeps the icons that the user chose by reading the four sizes of the icon of
/// the old launcher into one <c>.ico</c> and writing it into the new one.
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
	/// icon-less file: a copy or an icon that fails, or a launcher that is in use, leaves the old launcher whole.
	/// </remarks>
	public void ReplaceKeepingIcons(string launcher, string bundled)
	{
		string? icons = TryMakeIconFile(launcher);
		string staged = launcher + "." + Path.GetRandomFileName() + ".new";

		try
		{
			File.Copy(bundled, staged, overwrite: false);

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

	// The icons are read before the file is replaced. A launcher whose icons cannot be read gets the icon of the bundled one.
	private static string? TryMakeIconFile(string launcher)
	{
		string icon = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ico");
		string stem = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
		string[] pictures = [stem + "_16.png", stem + "_32.png", stem + "_48.png", stem + "_256.png"];
		IconSize[] sizes = [IconSize.Small, IconSize.Large, IconSize.ExtraLarge, IconSize.Jumbo];

		try
		{
			for (int i = 0; i < sizes.Length; i++)
			{
				using Icon extracted = IconUtilities.ExtractIcon(launcher, sizes[i]);
				using Bitmap bitmap = extracted.ToBitmap();

				bitmap.Save(pictures[i], ImageFormat.Bmp);
			}

			for (int i = 0; i < pictures.Length; i++)
			{
				using var picture = new FreeImageBitmap(pictures[i]);

				if (i == 0)
					picture.Save(icon);
				else
					picture.SaveAdd(icon);
			}

			return icon;
		}
		catch (Exception exception)
		{
			s_logger.Warn(exception, "The icons of the launcher {0} could not be read; the new launcher keeps its own.", launcher);

			if (File.Exists(icon))
				File.Delete(icon);

			return null;
		}
		finally
		{
			foreach (string picture in pictures)
			{
				if (File.Exists(picture))
					File.Delete(picture);
			}
		}
	}
}
