using NLog;
using System;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace TombIDE.Wpf.Imaging;

/// <summary>
/// Turns the path of a program (a sidebar shortcut, the game on the loading surface) into the icon that the shell shows for it. The icon is taken at 48 px and is scaled down by the
/// view, so it stays crisp at 28 and 32 px (never a 16 px icon scaled up). A program that has no icon, or is gone, gives no image.
/// </summary>
public sealed class ExecutableIconConverter : IValueConverter
{
	/// <summary>The size in pixels that the icon is asked for.</summary>
	public const int IconSize = 48;

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();
	private static readonly ConcurrentDictionary<string, BitmapSource?> s_cache = new(StringComparer.OrdinalIgnoreCase);

	/// <inheritdoc/>
	public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> value is string { Length: > 0 } path ? s_cache.GetOrAdd(path, Load) : null;

	/// <inheritdoc/>
	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> throw new NotSupportedException();

	[DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "PrivateExtractIconsW")]
	private static extern uint PrivateExtractIcons(string fileName, int iconIndex, int width, int height, IntPtr[] icons, uint[]? iconIds, uint count, uint flags);

	[DllImport("user32.dll")]
	private static extern bool DestroyIcon(IntPtr icon);

	private static BitmapSource? Load(string path)
	{
		try
		{
			// The first icon of the program at the size that is asked for (the best of the sizes that the file has, scaled by the system when none matches), then the icon that the shell
			// associates with the file for a file that has no icon resource of its own.
			return ExtractSized(path) ?? ExtractAssociated(path);
		}
		catch (Exception exception) when (exception is IOException or ArgumentException or Win32Exception or NotSupportedException)
		{
			s_logger.Warn(exception, "The icon of {0} could not be read.", path);

			return null;
		}
	}

	private static BitmapSource? ExtractSized(string path)
	{
		var handles = new IntPtr[1];

		if (PrivateExtractIcons(path, 0, IconSize, IconSize, handles, null, 1, 0) < 1 || handles[0] == IntPtr.Zero)
			return null;

		try
		{
			return Freeze(System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(handles[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()));
		}
		finally
		{
			DestroyIcon(handles[0]);
		}
	}

	private static BitmapSource? ExtractAssociated(string path)
	{
		using Icon? icon = Icon.ExtractAssociatedIcon(path);

		return icon is null ? null : Freeze(System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()));
	}

	private static BitmapSource Freeze(BitmapSource source)
	{
		source.Freeze();

		return source;
	}
}
