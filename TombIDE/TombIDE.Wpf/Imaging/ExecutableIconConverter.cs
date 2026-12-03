using Nickelony.Toolkit.NativeIcons.Platform;
using NLog;
using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TombIDE.Wpf.Imaging;

/// <summary>
/// Turns the path of a program (a sidebar shortcut, the game on the loading surface) into the icon that the shell shows for it. The icon is taken at 48 px and is scaled down by the
/// view, so it stays crisp at 28 and 32 px (never a 16 px icon scaled up). A program that has no icon, or is gone, gives no image.
/// </summary>
/// <remarks>
/// The icon is the one that the Windows shell shows for the file (<see cref="FileIconService"/> of the Toolkit): the icon resource of a program, or the icon of the type of a file that has
/// none.
/// </remarks>
public sealed class ExecutableIconConverter : IValueConverter
{
	/// <summary>The size in pixels that the icon is asked for.</summary>
	public const int IconSize = 48;

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();
	private static readonly FileIconService s_icons = new();
	private static readonly ConcurrentDictionary<string, BitmapSource?> s_cache = new(StringComparer.OrdinalIgnoreCase);

	/// <inheritdoc/>
	public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> value is string { Length: > 0 } path ? s_cache.GetOrAdd(path, Load) : null;

	/// <inheritdoc/>
	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> throw new NotSupportedException();

	private static BitmapSource? Load(string path)
	{
		try
		{
			FileIconResult result = s_icons.Get(new FileIconRequest { FilePath = path, PixelSize = IconSize, AllowVector = false });

			if (result.Outcome is not FileIconOutcome.Found || result.Image is null)
				return null;

			using var stream = new MemoryStream(result.ToIcoBytes());

			BitmapDecoder decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);

			return decoder.Frames.Count == 0 ? null : Freeze(decoder.Frames[0]);
		}
		catch (Exception exception) when (exception is IOException or ArgumentException or InvalidOperationException or NotSupportedException or FileFormatException)
		{
			s_logger.Warn(exception, "The icon of {0} could not be read.", path);

			return null;
		}
	}

	private static BitmapSource Freeze(BitmapSource source)
	{
		source.Freeze();

		return source;
	}
}
