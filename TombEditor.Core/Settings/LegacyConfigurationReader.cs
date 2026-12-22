using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using TombLib.Rendering;
using TombLib.Workbench.Settings;

namespace TombEditor.Settings;

/// <summary>
/// Turns the color theme of the old configuration into the id of a theme: the chosen theme and the UI brightness of earlier versions, each as the file holds it.
/// </summary>
/// <param name="colorTheme">The text of <c>UI_ColorTheme</c>, or <see langword="null"/> when the file has none.</param>
/// <param name="legacyBrightness">The text of <c>UI_FormColor_Brightness</c>, or <see langword="null"/>.</param>
/// <returns>The id of the theme, or <see langword="null"/> or an empty text for the default.</returns>
public delegate string? LegacyThemeResolver(string? colorTheme, string? legacyBrightness);

/// <summary>
/// What the old configuration file held: the value of every setting that it had, and why the values that could not be read were left out.
/// </summary>
/// <param name="Values">The settings that the file held a usable value of, in the order of the file; a value can equal the default.</param>
/// <param name="Problems">One sentence for each value that was left out, so its default applies.</param>
public sealed record LegacyConfigurationContent(IReadOnlyList<SettingValue> Values, IReadOnlyList<string> Problems);

/// <summary>
/// Reads the old configuration of Tomb Editor (<c>TombEditorConfiguration.xml</c>, written by the XML serializer of .NET) into the values of the settings,
/// as the old program read it, value by value.
/// </summary>
/// <remarks>
/// <para>
/// Each element is read as the serializer read it: numbers and switches as <see cref="XmlConvert"/> reads them, a choice by the exact name of its value, a text as
/// it is, white space included (the default separator of the autosave names is one space), and a structured element (a color, a tool, a layout) from the defaults of
/// its type with the parts that the element has.
/// An element that is missing keeps the default, which is how an older file that lacks the newer settings reads.
/// </para>
/// <para>
/// The old program fell back to the defaults of every setting when one value could not be read; here only that value is left out and named in
/// <see cref="LegacyConfigurationContent.Problems"/>. A color of the view whose alpha is zero takes its default color, as the old program did.
/// </para>
/// <para>
/// Three elements have no setting and are left out: the hotkeys (<c>UI_Hotkeys</c>, which reach the key bindings file by their own migration), the place of the
/// old color dialog and the last animation preset, which nothing reads.
/// </para>
/// </remarks>
public static partial class LegacyConfigurationReader
{
    private const string ColorSchemeElement = "UI_ColorScheme";
    private const string CustomColorsElement = "CustomColors";
    private const string ToolbarElement = "UI_ToolbarButtons";
    private const string CurrentLayoutElement = "Window_Layout";
    private const string SavedLayoutsElement = "Window_CustomLayouts";

    private static readonly (string Element, SettingDescriptor<ToolState> Descriptor)[] s_tools =
    [
        ("UI_LastGeometryTool", UiStateSettings.LastGeometryTool),
        ("UI_LastTexturingTool", UiStateSettings.LastTexturingTool),
        ("UI_LastObjectPlacementTool", UiStateSettings.LastObjectPlacementTool)
    ];

    /// <summary>
    /// Reads the old configuration file.
    /// </summary>
    /// <param name="file">The path of the file.</param>
    /// <param name="resolveTheme">Turns the theme elements into the id of a theme, or <see langword="null"/> to take <c>UI_ColorTheme</c> as it is.</param>
    /// <returns>The values, or <see langword="null"/> when the file is not an XML configuration (nothing of it can be read, as the old program read nothing).</returns>
    /// <exception cref="IOException">The file cannot be read now.</exception>
    /// <exception cref="UnauthorizedAccessException">Access to the file is denied now.</exception>
    public static LegacyConfigurationContent? ReadFile(string file, LegacyThemeResolver? resolveTheme = null)
    {
        XDocument document;

        try
        {
            using FileStream stream = new(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });

            // The old program read the file through an XmlReader that keeps white space, so a text of white space is that text, not an empty one.
            document = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }
        catch (XmlException)
        {
            return null;
        }

        return Read(document, resolveTheme);
    }

    /// <summary>
    /// Reads an old configuration.
    /// </summary>
    /// <param name="document">The XML of the configuration, loaded with <see cref="LoadOptions.PreserveWhitespace"/> to keep a text of white space as the old program did.</param>
    /// <param name="resolveTheme">Turns the theme elements into the id of a theme, or <see langword="null"/> to take <c>UI_ColorTheme</c> as it is.</param>
    /// <returns>The values, or <see langword="null"/> when the root is not a configuration.</returns>
    public static LegacyConfigurationContent? Read(XDocument document, LegacyThemeResolver? resolveTheme = null)
    {
        if (document.Root is not { Name.LocalName: "Configuration" } root)
            return null;

        var values = new List<SettingValue>();
        var problems = new List<string>();

        // An element that appears twice was read twice by the serializer, so the last one counts.
        Dictionary<string, XElement> elements = [];

        foreach (XElement element in root.Elements())
            elements[element.Name.LocalName] = element;

        foreach ((string name, XElement element) in elements)
        {
            // The earlier versions kept no old log by default and wrote the 0 into the file, so a 0 is no choice of the user and the new default applies.
            if (name == "Log_ArchiveN" && element.Value.Trim() == "0")
                continue;

            if (LegacyConfigurationMap.Find(name) is { } setting && !IsNil(element))
                Add(values, problems, setting.Descriptor, name, () => ReadPlain(element, setting.Descriptor.ValueType));
        }

        ReadTheme(elements, values, resolveTheme);
        ReadColors(elements, values, problems);
        ReadTools(elements, values, problems);
        ReadToolbar(elements, values, problems);
        ReadLayouts(elements, values, problems);
        ReadWindowPlacements(elements, values, problems);

        return new LegacyConfigurationContent(values, problems);
    }

    [GeneratedRegex(@"^Window_Form(?<window>\w+?)_(?<part>Position|Size|Maximized)$", RegexOptions.CultureInvariant)]
    private static partial Regex WindowPartPattern();

    private static void ReadTheme(Dictionary<string, XElement> elements, List<SettingValue> values, LegacyThemeResolver? resolveTheme)
    {
        string? colorTheme = Text(elements, "UI_ColorTheme");
        string? id = resolveTheme is null ? colorTheme : resolveTheme(colorTheme, Text(elements, "UI_FormColor_Brightness"));

        if (!string.IsNullOrWhiteSpace(id))
            values.Add(new SettingValue(ThemeSettings.ColorTheme, id));

        static string? Text(Dictionary<string, XElement> elements, string name)
            => elements.TryGetValue(name, out XElement? element) && !IsNil(element) ? element.Value : null;
    }

    private static void ReadColors(Dictionary<string, XElement> elements, List<SettingValue> values, List<string> problems)
    {
        if (!elements.TryGetValue(ColorSchemeElement, out XElement? scheme))
            return;

        // The serializer made a new scheme, whose colors are all zero, and the old program gave every color with no alpha its default.
        foreach (ViewColor color in ThemeSettings.ViewColors)
        {
            string name = ColorSchemeElement + "/" + color.FieldName;
            XElement? element = scheme.Element(color.FieldName);

            Add(values, problems, color.Descriptor, name, () =>
            {
                Vector4 vector = element is null ? Vector4.Zero : ReadVector4(element);

                return ColorText.Format(vector.W != 0.0f ? vector : ColorSchemeFields.Get(ColorScheme.Default, color.FieldName));
            });
        }

        string[] slots = scheme.Element(CustomColorsElement) is { } custom
            ? [.. custom.Elements("Vector4").Select(slot => TryRead(() => ReadVector4(slot), out Vector4 vector) ? CustomColorText(vector) : string.Empty)]
            : [.. Enumerable.Repeat(string.Empty, 16)];

        Add(values, problems, UiStateSettings.ColorPickerCustomColors, ColorSchemeElement + "/" + CustomColorsElement, () => CustomColors(slots));
    }

    private static void ReadTools(Dictionary<string, XElement> elements, List<SettingValue> values, List<string> problems)
    {
        foreach ((string name, SettingDescriptor<ToolState> descriptor) in s_tools)
        {
            if (!elements.TryGetValue(name, out XElement? element))
                continue;

            // The serializer made a new tool (the selection tool) and set the parts that the element has.
            Add(values, problems, descriptor, name, () =>
            {
                var tool = new EditorTool();

                if (element.Element(nameof(EditorTool.Tool)) is { } kind)
                    tool.Tool = (EditorToolType)ReadPlain(kind, typeof(EditorToolType));

                if (element.Element(nameof(EditorTool.TextureUVFixer)) is { } fixer)
                    tool.TextureUVFixer = (bool)ReadPlain(fixer, typeof(bool));

                if (element.Element(nameof(EditorTool.GridSize)) is { } grid)
                    tool.GridSize = (PaintGridSize)ReadPlain(grid, typeof(PaintGridSize));

                return ToolState.From(tool);
            });
        }
    }

    private static void ReadToolbar(Dictionary<string, XElement> elements, List<SettingValue> values, List<string> problems)
    {
        if (elements.TryGetValue(ToolbarElement, out XElement? element))
            Add(values, problems, UiStateSettings.ToolbarButtons, ToolbarElement, () => element.Elements("string").Select(static item => item.Value).ToArray());
    }

    private static void ReadLayouts(Dictionary<string, XElement> elements, List<SettingValue> values, List<string> problems)
    {
        if (elements.TryGetValue(CurrentLayoutElement, out XElement? current))
            Add(values, problems, UiStateSettings.CurrentLayout, CurrentLayoutElement, () => ReadLayout(current));

        if (elements.TryGetValue(SavedLayoutsElement, out XElement? saved))
            Add(values, problems, UiStateSettings.SavedLayouts, SavedLayoutsElement, () => saved.Elements("NamedLayout").Select(ReadLayout).ToArray());
    }

    // The serializer made a new layout and set the parts that the element has. The docking state of the old WinForms window (State) has no place in the editor any more.
    private static LayoutState ReadLayout(XElement element)
    {
        LayoutState layout = LayoutState.Default;

        if (element.Element("Name") is { } name)
            layout = layout with { Name = name.Value };

        if (element.Element("AvalonDockState") is { } dock)
            layout = layout with { DockState = dock.Value };

        if (element.Element("ToolboxPosition") is { } toolbox)
            layout = layout with { ToolboxPosition = ReadPoint(toolbox) };

        if (element.Element("ObjectBrushToolboxPosition") is { } brush)
            layout = layout with { ObjectBrushToolboxPosition = ReadPoint(brush) };

        if (element.Element("ShowToolbox") is { } showToolbox)
            layout = layout with { ShowToolbox = (bool)ReadPlain(showToolbox, typeof(bool)) };

        if (element.Element("ShowStats") is { } showStats)
            layout = layout with { ShowStats = (bool)ReadPlain(showStats, typeof(bool)) };

        if (element.Element("ShowFlybyTimeline") is { } showTimeline)
            layout = layout with { ShowFlybyTimeline = (bool)ReadPlain(showTimeline, typeof(bool)) };

        return layout;
    }

    private static void ReadWindowPlacements(Dictionary<string, XElement> elements, List<SettingValue> values, List<string> problems)
    {
        var placements = new Dictionary<string, WindowPlacement>(UiStateSettings.WindowPlacements.Default, StringComparer.Ordinal);
        bool any = false;

        foreach ((string name, XElement element) in elements)
        {
            if (WindowPartPattern().Match(name) is not { Success: true } match)
                continue;

            string window = match.Groups["window"].Value;
            WindowPlacement placement = placements.GetValueOrDefault(window) ?? new WindowPlacement(null, null, 0, 0, false);

            try
            {
                placements[window] = match.Groups["part"].Value switch
                {
                    "Position" => WithPosition(placement, ReadPoint(element)),
                    "Size" => WithSize(placement, element),
                    _ => placement with { IsMaximized = (bool)ReadPlain(element, typeof(bool)) }
                };

                any = true;
            }
            catch (FormatException exception)
            {
                problems.Add(name + ": " + exception.Message);
            }
        }

        if (any)
            values.Add(new SettingValue(UiStateSettings.WindowPlacements, placements));

        // The old position (-1, -1) is a window that was never moved.
        static WindowPlacement WithPosition(WindowPlacement placement, PixelPoint position)
            => position is { X: -1, Y: -1 } ? placement with { X = null, Y = null } : placement with { X = position.X, Y = position.Y };

        static WindowPlacement WithSize(WindowPlacement placement, XElement element)
            => placement with { Width = ReadChildInt(element, "Width"), Height = ReadChildInt(element, "Height") };
    }

    private static void Add(List<SettingValue> values, List<string> problems, SettingDescriptor descriptor, string name, Func<object> read)
    {
        object value;

        try
        {
            value = read();
        }
        catch (FormatException exception)
        {
            problems.Add(name + ": " + exception.Message);

            return;
        }

        if (descriptor.ValidateValue(value) is { } reason)
        {
            problems.Add(name + ": " + reason);

            return;
        }

        values.Add(new SettingValue(descriptor, value));
    }

    private static object ReadPlain(XElement element, Type type)
    {
        string text = element.Value;

        try
        {
            if (type == typeof(bool))
                return XmlConvert.ToBoolean(text);

            if (type == typeof(int))
                return XmlConvert.ToInt32(text);

            if (type == typeof(float))
                return XmlConvert.ToSingle(text);

            if (type == typeof(string))
                return text;

            if (type.IsEnum)
                return Enum.GetNames(type).Contains(text, StringComparer.Ordinal) ? Enum.Parse(type, text) : throw new FormatException("'" + text + "' names no " + type.Name + ".");
        }
        catch (OverflowException exception)
        {
            throw new FormatException("'" + text + "' is out of the range of a " + type.Name + ".", exception);
        }

        throw new InvalidOperationException("The old configuration held no value of the type " + type.Name + ".");
    }

    private static bool IsNil(XElement element)
        => (string?)element.Attribute(XName.Get("nil", "http://www.w3.org/2001/XMLSchema-instance")) == "true";

    private static PixelPoint ReadPoint(XElement element)
        => new(ReadChildInt(element, "X"), ReadChildInt(element, "Y"));

    private static int ReadChildInt(XElement element, string name)
        => element.Element(name) is { } child ? (int)ReadPlain(child, typeof(int)) : 0;

    private static Vector4 ReadVector4(XElement element)
        => new(ReadChildFloat(element, "X"), ReadChildFloat(element, "Y"), ReadChildFloat(element, "Z"), ReadChildFloat(element, "W"));

    private static float ReadChildFloat(XElement element, string name)
        => element.Element(name) is { } child ? (float)ReadPlain(child, typeof(float)) : 0.0f;

    private static bool TryRead<T>(Func<T> read, out T value)
        where T : struct
    {
        try
        {
            value = read();

            return true;
        }
        catch (FormatException)
        {
            value = default;

            return false;
        }
    }

    /// <summary>
    /// Writes a slot of the custom colors of the color picker: a color, or an empty text for a slot with no color (alpha zero).
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <returns>The text.</returns>
    internal static string CustomColorText(Vector4 slot)
        => slot.W > 0.0f ? ColorText.Format(slot) : string.Empty;

    /// <summary>
    /// Gets the setting of the custom colors: the empty list when every slot of the sixteen that a new scheme has is empty, else the slots.
    /// </summary>
    /// <param name="slots">The slots.</param>
    /// <returns>The value of the setting.</returns>
    internal static IReadOnlyList<string> CustomColors(IReadOnlyList<string> slots)
        => slots.Count == 16 && slots.All(static slot => slot.Length == 0) ? [] : slots;
}
