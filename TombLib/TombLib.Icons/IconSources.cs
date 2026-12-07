#nullable enable

using DarkUI.WPF;
using DarkUI.WPF.Theming;
using SharpVectors.Converters;
using SharpVectors.Renderers.Wpf;
using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Media;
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
    private static int s_generation;
    private static int s_version;
    private static ThemeDefinition? s_theme;
    private static int s_seenGeneration;
    private static readonly Regex HexColor = new(@"((?:fill|stroke|stop-color|flood-color|color)\s*[:=]\s*""?\s*)#([0-9a-fA-F]{6}|[0-9a-fA-F]{3})\b", RegexOptions.Compiled);

    static IconSources()
    {
        // A theme that is applied again with the same definition (Reapply) is told only by this event; the cache itself is dropped lazily, in Load, so the order of the
        // subscribers of the event does not matter.
        ThemeManager.ThemeDefinitionChanged += static _ => Interlocked.Increment(ref s_generation);
    }

    /// <summary>
    /// Gets or sets whether icon colors are inverted, so white glyphs stay visible on light palettes.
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
    {
        DropCacheOnThemeChange();

        var normalizedId = IconId.Parse(id.Path);
        var inverted = InvertColors;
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
    /// Copies an SVG, inverting its hex colors when asked and taking the colors of its themed elements from the palette.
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

        var inverted = Convert.ToInt32(hex, 16) ^ 0xFFFFFF;
        return $"{match.Groups[1].Value}#{inverted:X6}";
    }

    /// <summary>
    /// Loads a cached vector image from a relative category/name path.
    /// </summary>
    public static DrawingImage Load(string path) => Load(IconId.Parse(path));
}
