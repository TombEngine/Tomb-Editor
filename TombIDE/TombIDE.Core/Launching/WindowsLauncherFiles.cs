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
	public void ReplaceKeepingIcons(string launcher, string bundled)
	{
		string? icons = TryMakeIconFile(launcher);

		try
		{
			File.Copy(bundled, launcher, overwrite: true);

			if (icons is not null)
				IconUtilities.InjectIcon(launcher, icons);
		}
		finally
		{
			if (icons is not null)
				File.Delete(icons);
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
