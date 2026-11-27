using NLog;
using System;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace TombIDE.Wpf.Imaging;

/// <summary>
/// Turns the path of a program (a sidebar shortcut) into the icon that the shell shows for it. A program that has no icon, or is gone, gives no image.
/// </summary>
public sealed class ExecutableIconConverter : IValueConverter
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();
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
			using Icon? icon = Icon.ExtractAssociatedIcon(path);

			if (icon is null)
				return null;

			BitmapSource source = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());

			source.Freeze();

			return source;
		}
		catch (Exception exception) when (exception is IOException or ArgumentException or Win32Exception or NotSupportedException)
		{
			s_logger.Warn(exception, "The icon of {0} could not be read.", path);

			return null;
		}
	}
}
