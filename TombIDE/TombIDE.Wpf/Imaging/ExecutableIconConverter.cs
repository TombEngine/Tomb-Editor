using Nickelony.Toolkit.NativeIcons;
using Nickelony.Toolkit.NativeIcons.Platform;
using NLog;
using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TombIDE.Wpf.Imaging;

/// <summary>
/// Turns the path of a program (a sidebar shortcut, the game on the loading surface) into the icon that the shell shows for it. The icon is taken at 48 px by default and is scaled down by the
/// view, so it stays crisp at 28 and 32 px (never a 16 px icon scaled up); a view that shows it at another size gives that size as the converter parameter, and the shell gives it a frame of
/// its own (the history of the project switcher shows the 16 px icon). A program that has no icon, or is gone, gives no image. Icons are kept for each path, size and time that the file was written, so
/// an icon that was changed (the Game page writes one into the launcher), or a launcher that was not there before, is read again and never taken from an older entry.
/// </summary>
/// <remarks>
/// The icon of a program is read from the icon resource of the file itself (<see cref="ExecutableIconReader"/>), the image of it that fits the size best. The Windows shell keeps the icon of a path in
/// its image lists, and it keeps showing the old icon after a program was changed (the Game page writes an icon into the launcher), so the shell is asked (<see cref="FileIconService"/> of the Toolkit)
/// only for a file that has no icon resource: the icon of its type.
/// </remarks>
public sealed class ExecutableIconConverter : IValueConverter
{
	/// <summary>The size in pixels that the icon is asked for.</summary>
	public const int IconSize = 48;

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();
	private static readonly FileIconService s_icons = new();

	// The shell answers one icon request at a time: rows that ask together (the list of the switcher) are answered one after the other, so that none of them is refused.
	private static readonly object s_askLock = new();
	private static readonly ConcurrentDictionary<string, BitmapSource?> s_cache = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// Gets the icon of a program if it was read before, without reading anything.
	/// </summary>
	/// <param name="path">The path of the program.</param>
	/// <param name="pixelSize">The size of the icon in pixels.</param>
	/// <param name="icon">The icon, or <see langword="null"/> when the program has none or is gone.</param>
	/// <returns><see langword="true"/> when the icon (or its absence) was read before.</returns>
	public static bool TryGetCached(string path, int pixelSize, out BitmapSource? icon)
		=> s_cache.TryGetValue(KeyOf(path, pixelSize), out icon);

	/// <summary>
	/// Reads the icon of a program on a pool thread, and keeps it for the next time.
	/// </summary>
	/// <param name="path">The path of the program.</param>
	/// <param name="pixelSize">The size of the icon in pixels.</param>
	/// <returns>The frozen icon, or <see langword="null"/> when the program has none or is gone.</returns>
	public static Task<BitmapSource?> LoadAsync(string path, int pixelSize)
		=> Task.Run(() => s_cache.GetOrAdd(KeyOf(path, pixelSize), _ => Load(path, pixelSize)));

	/// <inheritdoc/>
	public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> value is string { Length: > 0 } path ? s_cache.GetOrAdd(KeyOf(path, SizeOf(parameter)), _ => Load(path, SizeOf(parameter))) : null;

	/// <inheritdoc/>
	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> throw new NotSupportedException();

	private static int SizeOf(object? parameter)
		=> parameter switch
		{
			int size and > 0 => size,
			string text when int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int size) && size > 0 => size,
			_ => IconSize
		};

	// A file that is not there has the same time every time, so a miss is kept for as long as the file is missing, and the file that appears later has a key of its own.
	private static string KeyOf(string path, int pixelSize)
		=> pixelSize.ToString(CultureInfo.InvariantCulture) + "|" + WriteTicks(path).ToString(CultureInfo.InvariantCulture) + "|" + path;

	private static long WriteTicks(string path)
	{
		try
		{
			return File.GetLastWriteTimeUtc(path).Ticks;
		}
		catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException or UnauthorizedAccessException)
		{
			return -1;
		}
	}

	private static BitmapSource? Load(string path, int pixelSize)
		=> ReadResource(path, pixelSize) ?? ReadFromShell(path, pixelSize);

	// The image of the icon resource of a program that fits the size best: the exact size when the icon has it, else the next larger one, else the largest. The view scales it to the size it shows.
	private static BitmapSource? ReadResource(string path, int pixelSize)
	{
		if (!string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase))
			return null;

		try
		{
			IconImageSet? icons = ExecutableIconReader.Read(path);

			if (icons is null or { Count: 0 })
				return null;

			using var stream = new MemoryStream(IcoCodec.Encode(new IconImageSet([icons.FindBestFit(pixelSize)])));

			BitmapDecoder decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);

			return decoder.Frames.Count == 0 ? null : Detach(decoder.Frames[0]);
		}
		catch (Exception exception) when (exception is IOException or InvalidDataException or ArgumentException or InvalidOperationException or NotSupportedException or UnauthorizedAccessException or FileFormatException)
		{
			// A program whose resources cannot be read gets the icon that the shell has for it.
			s_logger.Debug(exception, "The icon resource of {0} could not be read.", path);

			return null;
		}
	}

	private static BitmapSource? ReadFromShell(string path, int pixelSize)
	{
		try
		{
			FileIconResult result;

			lock (s_askLock)
				result = s_icons.Get(new FileIconRequest { FilePath = path, PixelSize = pixelSize, AllowVector = false });

			if (result.Outcome is not FileIconOutcome.Found || result.Image is null)
				return null;

			using var stream = new MemoryStream(result.ToIcoBytes());

			BitmapDecoder decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);

			return decoder.Frames.Count == 0 ? null : Detach(decoder.Frames[0]);
		}
		catch (Exception exception) when (exception is IOException or ArgumentException or InvalidOperationException or NotSupportedException or FileFormatException)
		{
			s_logger.Warn(exception, "The icon of {0} could not be read.", path);

			return null;
		}
	}

	// The pixels are copied out of the decoder, which belongs to the thread that read the icon: the frozen copy belongs to no thread and can be drawn on any.
	private static BitmapSource Detach(BitmapSource frame)
	{
		int stride = (frame.PixelWidth * frame.Format.BitsPerPixel + 7) / 8;
		byte[] pixels = new byte[stride * frame.PixelHeight];

		frame.CopyPixels(pixels, stride, 0);

		BitmapSource copy = BitmapSource.Create(frame.PixelWidth, frame.PixelHeight, frame.DpiX, frame.DpiY, frame.Format, frame.Palette, pixels, stride);

		copy.Freeze();

		return copy;
	}
}
