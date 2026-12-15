using Nickelony.Toolkit.NativeIcons;
using Nickelony.Toolkit.NativeIcons.Platform;
using NLog;
using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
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
/// only for a file that has no icon resource (or is too large to be read for it): the icon of its type. The icon resources of a file are read once for all the sizes, and the caches keep the most
/// recently used entries up to a number.
/// </remarks>
public sealed class ExecutableIconConverter : IValueConverter
{
	/// <summary>The size in pixels that the icon is asked for.</summary>
	public const int IconSize = 48;

	// A program larger than this is not read for its icon resource (the reader takes only the headers and the resource section, but the limit stays as a guard for the size of what is parsed): the shell gives its icon.
	private const long MaxResourceFileSize = 32L * 1024 * 1024;

	private const int ImageCapacity = 256;
	private const int ResourceCapacity = 32;

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();
	private static readonly FileIconService s_icons = new();

	// The shell answers one icon request at a time: rows that ask together (the list of the switcher) are answered one after the other, so that none of them is refused.
	private static readonly object s_askLock = new();
	private static readonly BoundedCache<string, BitmapSource?> s_cache = new(ImageCapacity, StringComparer.OrdinalIgnoreCase);

	// The icon resources of a program, kept for each path and time that it was written, so that the sizes of one program share one read of the file.
	private static readonly object s_resourceLock = new();
	private static readonly BoundedCache<string, IconImageSet?> s_resources = new(ResourceCapacity, StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// Gets the icon of a program if it was read before, without reading anything.
	/// </summary>
	/// <param name="path">The path of the program.</param>
	/// <param name="pixelSize">The size of the icon in pixels.</param>
	/// <param name="icon">The icon, or <see langword="null"/> when the program has none or is gone.</param>
	/// <returns><see langword="true"/> when the icon (or its absence for a program that has none) was read before; a program that is not there is never remembered.</returns>
	public static bool TryGetCached(string path, int pixelSize, out BitmapSource? icon)
		=> s_cache.TryGet(KeyOf(path, pixelSize, WriteTicks(path)), out icon);

	/// <summary>
	/// Reads the icon of a program on a pool thread, and keeps it for the next time.
	/// </summary>
	/// <param name="path">The path of the program.</param>
	/// <param name="pixelSize">The size of the icon in pixels.</param>
	/// <returns>The frozen icon, or <see langword="null"/> when the program has none or is gone.</returns>
	public static Task<BitmapSource?> LoadAsync(string path, int pixelSize)
		=> Task.Run(() => Get(path, pixelSize));

	/// <inheritdoc/>
	public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> value is string { Length: > 0 } path ? Get(path, SizeOf(parameter)) : null;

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

	// A program that is not there has no icon to keep: the answer is not kept, so a launcher that appears, or a path that was only stale for a moment, is asked again.
	private static BitmapSource? Get(string path, int pixelSize)
	{
		long ticks = WriteTicks(path);

		if (ticks < 0)
			return null;

		string key = KeyOf(path, pixelSize, ticks);

		if (s_cache.TryGet(key, out BitmapSource? kept))
			return kept;

		BitmapSource? icon = Load(path, pixelSize, ticks, out bool keep);

		// A read that failed for a reason that may pass (the file is locked, or the access is refused for the moment) is not kept: the next ask reads the file again. Two reads of one icon at the
		// same time (a row that is made again while its first read runs) both get the image that was kept first, so every view of the icon shows the same image as the cache.
		return keep ? s_cache.GetOrAdd(key, icon) : icon;
	}

	private static string KeyOf(string path, int pixelSize, long writeTicks)
		=> pixelSize.ToString(CultureInfo.InvariantCulture) + "|" + writeTicks.ToString(CultureInfo.InvariantCulture) + "|" + path;

	private static long WriteTicks(string path)
	{
		try
		{
			// File.GetLastWriteTimeUtc gives a fixed date for a file that is not there; here "not there" is -1.
			var file = new FileInfo(path);

			return file.Exists ? file.LastWriteTimeUtc.Ticks : -1;
		}
		catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException or UnauthorizedAccessException)
		{
			return -1;
		}
	}

	private static BitmapSource? Load(string path, int pixelSize, long writeTicks, out bool keep)
		=> ReadResource(path, pixelSize, writeTicks, out keep) ?? ReadFromShell(path, pixelSize);

	// The image of the icon resource of a program that fits the size best: the exact size when the icon has it, else the next larger one, else the largest. The view scales it to the size it shows.
	private static BitmapSource? ReadResource(string path, int pixelSize, long writeTicks, out bool keep)
	{
		keep = true;

		if (!string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase))
			return null;

		try
		{
			IconImageSet? icons = ReadResources(path, writeTicks, out bool transient);

			keep = !transient;

			if (icons is null or { Count: 0 })
				return null;

			using var stream = new MemoryStream(IcoCodec.Encode(new IconImageSet([icons.FindBestFit(pixelSize)])));

			BitmapDecoder decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);

			return decoder.Frames.Count == 0 ? null : Detach(decoder.Frames[0]);
		}
		catch (Exception exception) when (exception is IOException or InvalidDataException or ArgumentException or InvalidOperationException or NotSupportedException or UnauthorizedAccessException or FileFormatException or ExternalException)
		{
			// A program whose resources cannot be read gets the icon that the shell has for it.
			s_logger.Debug(exception, "The icon resource of {0} could not be read.", path);

			return null;
		}
	}

	// One read of the file for every size: the images of the icon are kept for the path and the time that the file was written. A file above the limit is not read at all.
	private static IconImageSet? ReadResources(string path, long writeTicks, out bool transient)
	{
		string key = writeTicks.ToString(CultureInfo.InvariantCulture) + "|" + path;

		transient = false;

		lock (s_resourceLock)
		{
			if (s_resources.TryGet(key, out IconImageSet? kept))
				return kept;

			IconImageSet? icons = ReadFile(path, out transient);

			if (!transient)
				s_resources.Set(key, icons);

			return icons;
		}
	}

	// Only the headers and the resource section are read. A file whose resources are damaged has no icon resource for every size alike, so that failure is kept like an empty answer and the shell gives the icon.
	// A file that cannot be opened for the moment (it is locked, or the access is refused) may be readable later with the write time unchanged, so that failure is reported as transient and is not kept.
	private static IconImageSet? ReadFile(string path, out bool transient)
	{
		transient = false;

		try
		{
			return new FileInfo(path).Length > MaxResourceFileSize ? null : ExecutableIconReader.Read(path);
		}
		catch (Exception exception) when (exception is (IOException and not (FileNotFoundException or DirectoryNotFoundException)) or UnauthorizedAccessException)
		{
			s_logger.Debug(exception, "The icon resource of {0} cannot be opened for now.", path);

			transient = true;

			return null;
		}
		catch (Exception exception) when (exception is IOException or InvalidDataException or ArgumentException)
		{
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
		catch (Exception exception) when (exception is IOException or ArgumentException or InvalidOperationException or NotSupportedException or FileFormatException or ExternalException)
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
