#nullable enable

using DarkUI.WPF;
using DarkUI.WPF.Theming;
using SharpVectors.Converters;
using SharpVectors.Renderers.Wpf;
using NLog;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml.Linq;

namespace TombLib.Icons;

/// <summary>
/// Loads embedded SVG icons as frozen WPF vector images.
/// </summary>
public static class IconSources
{
    private const string AssemblyPrefix = "TombLib.Icons.Svg.";
    private static readonly Assembly Assembly = typeof(IconSources).Assembly;
    private const string TokenAttribute = "data-token";
    private static readonly ConcurrentDictionary<(IconId Id, bool Inverted), DrawingImage> Cache = new();
    private static readonly ConcurrentDictionary<(IconId Id, bool Inverted), DrawingImage> ThemedCache = new();
    private static readonly object s_themeLock = new();
    private static readonly Dictionary<(IconId Id, Dispatcher Dispatcher), DrawingImage> s_liveImages = [];
    private static readonly object s_liveLock = new();
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();
    private static int s_generation;
    private static int s_version;
    private static ThemeDefinition? s_theme;
    private static int s_seenGeneration;

    // A color that is nearly gray is a glyph color (white, light and dark grays of the line icons) and is inverted for a light palette; a color with a hue (a red, a yellow, a blue) keeps
    // the meaning that it was drawn with and its hue. The grays of the catalog differ by at most 2 per channel and the first colors with a hue by 45.
    private const int GrayTolerance = 16;

    private const double LightColorThreshold = 0.6;

    private static readonly Regex HexColor = new(@"((?:fill|stroke|stop-color|flood-color|color)\s*[:=]\s*""?\s*)#([0-9a-fA-F]{6}|[0-9a-fA-F]{3})\b", RegexOptions.Compiled);

    static IconSources()
    {
        // A theme that is applied again with the same definition (Reapply) is told only by this event; the cache itself is dropped lazily, in Load, so the order of the
        // subscribers of the event does not matter.
        ThemeManager.ThemeDefinitionChanged += static _ =>
        {
            Interlocked.Increment(ref s_generation);
            QueueLiveRefresh();
        };
    }

    /// <summary>
    /// Gets or sets whether the gray icon colors are inverted, so white glyphs stay visible on light palettes; a color with a hue keeps its hue (a light one is made darker).
    /// Set this before icons are loaded.
    /// </summary>
    public static bool InvertColors { get; set; }

    /// <summary>
    /// Gets a number that changes whenever the theme changes. A caller that keeps loaded icons (a cache of images) compares it to know that they are out of date.
    /// </summary>
    public static int Version
    {
        get
        {
            DropCacheOnThemeChange();

            return Volatile.Read(ref s_version);
        }
    }

    /// <summary>
    /// Loads a cached vector image for the specified icon.
    /// </summary>
    public static DrawingImage Load(IconId id)
        => Load(id, InvertColors);

    /// <summary>
    /// Loads a cached vector image of the icon with the colors of its file, whatever the palette: a glyph that sits on a fill that the caller chooses (the tiles of the sector types, which
    /// pick the white or the black glyph by the brightness of the tile) must not be inverted for a light palette.
    /// </summary>
    /// <param name="id">The icon.</param>
    /// <returns>The frozen image.</returns>
    public static DrawingImage LoadUninverted(IconId id)
        => Load(id, false);

    /// <summary>
    /// Loads a cached vector image of the icon with the colors of its file from a relative category/name path. See <see cref="LoadUninverted(IconId)"/>.
    /// </summary>
    /// <param name="path">The relative path.</param>
    /// <returns>The frozen image.</returns>
    public static DrawingImage LoadUninverted(string path) => LoadUninverted(IconId.Parse(path));

    /// <summary>
    /// Loads a cached vector image of the icon with its grays inverted, whatever the palette: the black glyph for a bright fill that the caller chooses. It is the counterpart of
    /// <see cref="LoadUninverted(string)"/>, so an icon needs no second file for bright tiles.
    /// </summary>
    /// <param name="path">The relative path.</param>
    /// <returns>The frozen image.</returns>
    public static DrawingImage LoadInverted(string path) => Load(IconId.Parse(path), true);

    private static DrawingImage Load(IconId id, bool inverted)
    {
        DropCacheOnThemeChange();

        var normalizedId = IconId.Parse(id.Path);
        var cacheKey = (normalizedId, inverted);

        if (Cache.TryGetValue(cacheKey, out var cached) || ThemedCache.TryGetValue(cacheKey, out cached))
            return cached;

        var image = Create(cacheKey, out var isComplete, out var isThemed);

        // An icon whose palette tokens could not be read (off the UI thread, or before the application exists) shows the colors of the file and is not kept.
        if (!isComplete)
            return image;

        // An icon that takes palette colors is kept only until the theme changes; the others depend on nothing but the inversion and are kept for good.
        return isThemed ? ThemedCache.GetOrAdd(cacheKey, image) : Cache.GetOrAdd(cacheKey, image);
    }

    /// <summary>
    /// Loads an image that follows the theme: the same image comes back for the same icon on a thread, and its drawing is replaced when the theme changes (a light palette inverts
    /// the glyph colors), so a view that took the image once, with a binding that evaluates once, a markup extension or a static field, shows the icon of the theme that is applied.
    /// </summary>
    /// <remarks>
    /// The image is not frozen: it belongs to the thread that asked for it, like any element that shows it, and the drawing is replaced on that thread after the theme change reached every
    /// handler. Use <see cref="Load(IconId)"/> where the image is handed to another thread, or where the caller loads again by itself when the theme changes.
    /// </remarks>
    /// <param name="id">The icon.</param>
    /// <returns>The image.</returns>
    public static DrawingImage LoadLive(IconId id)
    {
        (IconId Id, Dispatcher Dispatcher) key = (IconId.Parse(id.Path), Dispatcher.CurrentDispatcher);

        lock (s_liveLock)
        {
            if (s_liveImages.TryGetValue(key, out var known))
                return known;
        }

        var image = new DrawingImage(Load(key.Id).Drawing);

        lock (s_liveLock)
        {
            if (s_liveImages.TryGetValue(key, out var raced))
                return raced;

            s_liveImages[key] = image;
        }

        return image;
    }

    /// <summary>
    /// Loads an image that follows the theme from a relative category/name path. See <see cref="LoadLive(IconId)"/>.
    /// </summary>
    /// <param name="path">The relative path, such as <c>General/plus_math</c>.</param>
    /// <returns>The image.</returns>
    public static DrawingImage LoadLive(string path) => LoadLive(IconId.Parse(path));

    // The handlers of the event run in the order they subscribed, and the one that sets InvertColors may come after this one, so the drawings are replaced once the event is through.
    private static void QueueLiveRefresh()
    {
        Dispatcher[] dispatchers;

        lock (s_liveLock)
            dispatchers = [.. s_liveImages.Keys.Select(static key => key.Dispatcher).Distinct()];

        foreach (var dispatcher in dispatchers)
            _ = dispatcher.BeginInvoke(DispatcherPriority.Background, () => RefreshLive(dispatcher));
    }

    private static void RefreshLive(Dispatcher dispatcher)
    {
        KeyValuePair<(IconId Id, Dispatcher Dispatcher), DrawingImage>[] images;

        lock (s_liveLock)
            images = [.. s_liveImages.Where(pair => pair.Key.Dispatcher == dispatcher)];

        foreach (var pair in images)
        {
            if (pair.Value.IsFrozen)
            {
                // A style or a template froze this image, so it cannot take another drawing: the next load gets a new one, and this one keeps the drawing it has.
                s_logger.Warn("The live icon {0} was frozen by a style or a template and does not follow the theme.", pair.Key.Id);

                lock (s_liveLock)
                    _ = s_liveImages.Remove(pair.Key);

                continue;
            }

            var drawing = Load(pair.Key.Id).Drawing;

            if (!ReferenceEquals(pair.Value.Drawing, drawing))
                pair.Value.Drawing = drawing;
        }
    }

    // The palette of the theme that is applied is read when a themed icon is loaded, so those icons are dropped when the theme changed since the last load.
    private static void DropCacheOnThemeChange()
    {
        var theme = ThemeManager.Current;
        var generation = Volatile.Read(ref s_generation);

        lock (s_themeLock)
        {
            if (ReferenceEquals(theme, s_theme) && generation == s_seenGeneration)
                return;

            s_theme = theme;
            s_seenGeneration = generation;
            s_version++;
            ThemedCache.Clear();
        }
    }

    private static DrawingImage Create((IconId Id, bool Inverted) key, out bool isComplete, out bool isThemed)
    {
        var resourceName = $"{AssemblyPrefix}{key.Id.ResourcePath}.svg";
        using var stream = Assembly.GetManifestResourceStream(resourceName)
                           ?? throw new FileNotFoundException($"Embedded SVG not found: {resourceName}");
        using var buffer = new MemoryStream();
        isComplete = WriteSvg(stream, buffer, key.Inverted, out isThemed);
        buffer.Position = 0;
        var size = ReadViewportSize(buffer);
        buffer.Position = 0;

        var settings = new WpfDrawingSettings { IncludeRuntime = false, TextAsGeometry = true };
        using var reader = new FileSvgReader(settings);
        var bounds = new Rect(0, 0, size.Width, size.Height);
        var viewport = new DrawingGroup { ClipGeometry = new RectangleGeometry(bounds) };
        viewport.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(bounds)));
        viewport.Children.Add(reader.Read(buffer));
        var image = new DrawingImage(viewport);
        image.Freeze();

        return image;
    }

    /// <summary>
    /// Reads the size of the SVG view box. Icons are 16 by 16 unless the file declares another size, such as the 24 pixel transport icons.
    /// </summary>
    private static Size ReadViewportSize(Stream stream)
    {
        var viewBox = XDocument.Load(stream).Root?.Attribute("viewBox")?.Value;
        if (viewBox is null)
            return new Size(16, 16);

        var parts = viewBox.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 4 || !double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var width) || !double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var height))
            return new Size(16, 16);

        return new Size(width, height);
    }

    /// <summary>
    /// Copies an SVG, inverting its gray hex colors, and darkening its light ones that have a hue, when asked and taking the colors of its themed elements from the palette.
    /// </summary>
    private static bool WriteSvg(Stream source, Stream destination, bool inverted, out bool isThemed)
    {
        using var reader = new StreamReader(source);
        var svg = reader.ReadToEnd();

        if (inverted)
            svg = HexColor.Replace(svg, InvertColor);

        isThemed = svg.Contains(TokenAttribute, StringComparison.Ordinal);

        var bytes = Encoding.UTF8.GetBytes(ApplyThemeColors(svg, out var isComplete));
        destination.Write(bytes, 0, bytes.Length);

        return isComplete;
    }

    // An element with a data-token attribute (the severity icons) takes its fill and stroke from the palette token that the attribute names, so that it is
    // never inverted. The file draws it in rgb() (which the hex inversion does not touch) with the color of the Dark palette, for tools that read the file alone.
    // isComplete is false when a token could not be read, so the caller does not keep the image.
    private static string ApplyThemeColors(string svg, out bool isComplete)
    {
        isComplete = true;

        if (!svg.Contains(TokenAttribute, StringComparison.Ordinal))
            return svg;

        if (Application.Current is not { } application || !application.Dispatcher.CheckAccess())
        {
            isComplete = false;

            return svg;
        }

        var document = XDocument.Parse(svg);

        foreach (var element in document.Descendants())
        {
            if (element.Attribute(TokenAttribute) is not { } token)
                continue;

            var color = ThemeTokens.Color(token.Value);

            if (color.A == 0)
            {
                isComplete = false;

                continue;
            }

            foreach (var name in new[] { "fill", "stroke" })
            {
                if (element.Attribute(name) is not { } paint || paint.Value == "none")
                    continue;

                paint.Value = $"#{color.R:X2}{color.G:X2}{color.B:X2}";

                // A token with an alpha (a translucent palette color) keeps it.
                if (color.A < 255)
                    element.SetAttributeValue(name + "-opacity", (color.A / 255.0).ToString("0.###", CultureInfo.InvariantCulture));
            }
        }

        return document.ToString(SaveOptions.DisableFormatting);
    }

    private static string InvertColor(Match match)
    {
        var hex = match.Groups[2].Value;
        if (hex.Length == 3)
            hex = string.Concat(hex[0], hex[0], hex[1], hex[1], hex[2], hex[2]);

        var value = Convert.ToInt32(hex, 16);
        int red = (value >> 16) & 0xFF;
        int green = (value >> 8) & 0xFF;
        int blue = value & 0xFF;

        if (Math.Max(red, Math.Max(green, blue)) - Math.Min(red, Math.Min(green, blue)) > GrayTolerance)
            return $"{match.Groups[1].Value}#{DarkenLightColor(red, green, blue):X6}";

        var inverted = value ^ 0xFFFFFF;
        return $"{match.Groups[1].Value}#{inverted:X6}";
    }

    // A color with a hue keeps its hue and its saturation on a light palette; only a light one (a pastel blue, which is not seen on white) is made as dark as it was light.
    private static int DarkenLightColor(int red, int green, int blue)
    {
        double r = red / 255.0;
        double g = green / 255.0;
        double b = blue / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double lightness = (max + min) / 2.0;

        if (lightness <= LightColorThreshold)
            return (red << 16) | (green << 8) | blue;

        double delta = max - min;
        double saturation = delta / (1.0 - Math.Abs((2.0 * lightness) - 1.0));
        double hue = max == r ? ((g - b) / delta) % 6.0 : max == g ? ((b - r) / delta) + 2.0 : ((r - g) / delta) + 4.0;

        if (hue < 0.0)
            hue += 6.0;

        double darkened = 1.0 - lightness;
        double chroma = (1.0 - Math.Abs((2.0 * darkened) - 1.0)) * saturation;
        double x = chroma * (1.0 - Math.Abs((hue % 2.0) - 1.0));
        double offset = darkened - (chroma / 2.0);

        (double redPart, double greenPart, double bluePart) = (int)hue switch
        {
            0 => (chroma, x, 0.0),
            1 => (x, chroma, 0.0),
            2 => (0.0, chroma, x),
            3 => (0.0, x, chroma),
            4 => (x, 0.0, chroma),
            _ => (chroma, 0.0, x)
        };

        static int Channel(double value)
            => (int)Math.Round(Math.Clamp(value, 0.0, 1.0) * 255.0, MidpointRounding.AwayFromZero);

        return (Channel(redPart + offset) << 16) | (Channel(greenPart + offset) << 8) | Channel(bluePart + offset);
    }

    /// <summary>
    /// Loads a cached vector image from a relative category/name path.
    /// </summary>
    public static DrawingImage Load(string path) => Load(IconId.Parse(path));
}
