using System;
using System.Collections.Concurrent;
using System.IO;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using TombLib.Icons;

namespace TombLib.Workbench.Wpf.Surfaces;

/// <summary>
/// Turns the icon key of a command (<c>WithIcon</c>) into the image a menu item or a toolbar button shows.
/// </summary>
/// <remarks>
/// <para>
/// A key is one of:
/// </para>
/// <list type="bullet">
/// <item><description>
/// <c>Category/Name</c>, an icon of <c>TombLib.Icons</c> (<c>Actions/Play</c>), a vector image that follows the theme.
/// </description></item>
/// <item><description>
/// A <c>pack://</c> URI, or a path ending in <c>.png</c>, for the PNG resources of the studio.
/// </description></item>
/// <item><description>
/// Anything the host resolver turns into an image, which is asked first.
/// </description></item>
/// </list>
/// <para>
/// A key that names no image gives no icon and logs one warning, so a missing resource never stops a menu from opening.
/// </para>
/// </remarks>
public sealed partial class WorkbenchIconFactory
{
    private readonly Func<string, ImageSource?>? _resolve;
    private readonly ILogger _logger;
    private readonly ConcurrentDictionary<string, ImageSource?> _resources = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, bool> _warned = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkbenchIconFactory"/> class.
    /// </summary>
    /// <param name="resolve">
    /// Turns a key into an image before the built-in rules run, or returns <see langword="null"/> to leave the key to them; may be
    /// <see langword="null"/>. The image should be frozen.
    /// </param>
    /// <param name="logger">Receives the one warning of a key that names no image, or <see langword="null"/> to log nowhere.</param>
    public WorkbenchIconFactory(Func<string, ImageSource?>? resolve = null, ILogger<WorkbenchIconFactory>? logger = null)
    {
        _resolve = resolve;
        _logger = logger ?? NullLogger<WorkbenchIconFactory>.Instance;
    }

    /// <summary>Creates the image for an icon key.</summary>
    /// <param name="key">The icon key of a command.</param>
    /// <returns>The image, or <see langword="null"/> when the key names none.</returns>
    public object? Create(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return null;

        try
        {
            if (_resolve?.Invoke(key) is { } custom)
                return Wrap(custom);

            if (IsResourceKey(key))
                return LoadResource(key) is { } image ? Wrap(image) : WarnOnce(key);

            return new ThemedIconImage(IconId.Parse(key));
        }
        catch (Exception exception) when (exception is ArgumentException or FileNotFoundException or IOException or UriFormatException or NotSupportedException)
        {
            return WarnOnce(key, exception);
        }
    }

    private static bool IsResourceKey(string key)
        => key.StartsWith("pack://", StringComparison.OrdinalIgnoreCase) || key.EndsWith(".png", StringComparison.OrdinalIgnoreCase);

    private static Image Wrap(ImageSource source)
    {
        var image = new Image { Source = source };

        image.SetResourceReference(System.Windows.FrameworkElement.StyleProperty, "SmallImageIcon");

        return image;
    }

    private ImageSource? LoadResource(string key)
    {
        return _resources.GetOrAdd(key, static resourceKey =>
        {
            var uri = new Uri(resourceKey, resourceKey.StartsWith("pack://", StringComparison.OrdinalIgnoreCase) ? UriKind.Absolute : UriKind.RelativeOrAbsolute);
            var bitmap = new BitmapImage();

            bitmap.BeginInit();
            bitmap.UriSource = uri;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();

            return bitmap;
        });
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The icon '{Key}' of a command could not be loaded, so the command shows no icon.")]
    private static partial void LogIconNotLoaded(ILogger logger, Exception? exception, string key);

    private object? WarnOnce(string key, Exception? exception = null)
    {
        if (_warned.TryAdd(key, true))
            LogIconNotLoaded(_logger, exception, key);

        return null;
    }
}
