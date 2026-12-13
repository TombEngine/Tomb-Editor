using System.Globalization;
using System.IO;
using System.Xml;
using System.Xml.Linq;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>The result of one file: the margins that count, and the margins that a <c>spacing-ok</c> comment exempts.</summary>
/// <param name="Findings">The one-sided sibling margins that count.</param>
/// <param name="Exemptions">The one-sided sibling margins that a comment with a reason exempts; the ratchet counts these too, so they cannot grow unreviewed.</param>
internal sealed record FileScan(List<SpacingFinding> Findings, List<SpacingFinding> Exemptions);

/// <summary>One element that spaces itself from its siblings with its own margin.</summary>
/// <param name="Line">The 1-based line of the element in its file.</param>
/// <param name="Element">The name of the element, without its prefix.</param>
/// <param name="Parent">The name of the panel that holds it, without its prefix.</param>
/// <param name="Margin">The margin as written, or the value of the thickness resource that it names.</param>
internal sealed record SpacingFinding(int Line, string Element, string Parent, string Margin);

/// <summary>
/// Finds the one-sided sibling margins of a XAML file, the old way of spacing siblings that the spaced panels replace (<c>SpacedStackPanel.Spacing</c>,
/// <c>SpacedGrid.RowSpacing</c> and <c>ColumnSpacing</c>). It is the heuristic of <see cref="SpacingRatchetTests"/>, and the parity lanes use the report of the ratchet to
/// see what is left.
/// </summary>
/// <remarks>
/// <para>
/// An element is a one-sided sibling margin when all of these hold:
/// </para>
/// <list type="number">
/// <item>It has a <c>Margin</c> attribute, written as a thickness (<c>"0,8,0,0"</c>, <c>"0,3"</c>) or as a <c>StaticResource</c> or <c>DynamicResource</c> of a
/// <c>Thickness</c> that the product declares, or a <c>Margin</c> property element (<c>&lt;SpacedStackPanel.Margin&gt;&lt;Thickness Top="{StaticResource Metric_MediumThicknessWidth}" /&gt;</c>,
/// whose numbers are literals or <c>StaticResource</c> keys of a <c>Double</c> that the product declares). Bindings, template bindings and other markup extensions are not read.</item>
/// <item>The margin has non-zero sides on one axis only: left and right, or top and bottom, never both. That is "exactly one non-zero side" and "both sides of one axis".
/// A margin on all sides (<c>"6"</c>, <c>"4,4"</c>) and an indent that also moves the other axis (<c>"19,8,0,0"</c>) are insets, and so is any margin
/// with a negative side, which is an overlap.</item>
/// <item>Its parent is a panel that lays out its children next to each other (<c>Grid</c>, <c>StackPanel</c>, <c>DockPanel</c>, <c>WrapPanel</c>, <c>UniformGrid</c>, the spaced
/// panels), and the parent has at least two children.</item>
/// <item>No XAML comment of the form <c>&lt;!-- spacing-ok: why --&gt;</c> stands directly before the element. The reason after the colon is required; a bare
/// <c>spacing-ok</c> exempts nothing. The comment is for the margins that are not spacing: a hairline that has to touch its neighbour, a gutter that a template needs, an indent. The
/// ratchet counts the exemptions of each file too.</item>
/// </list>
/// <para>
/// The margins in setters of styles, and the margins that bindings or template bindings give, are not counted: nothing says what their siblings are.
/// </para>
/// </remarks>
internal static class SpacingScan
{
    /// <summary>The comment that exempts the element after it, when a reason follows the colon.</summary>
    public const string OptOut = "spacing-ok";

    private static readonly HashSet<string> s_panels = new(StringComparer.Ordinal)
    {
        "Grid", "StackPanel", "DockPanel", "WrapPanel", "UniformGrid", "VirtualizingStackPanel", "ToolBarPanel", "TabPanel",
        "SpacedGrid", "SpacedStack", "SpacedStackPanel", "SpacedDockPanel", "SpacedUniformGrid", "SpacedWrapPanel"
    };

    private static readonly Lazy<(Dictionary<string, string> Thicknesses, Dictionary<string, string> Doubles)> s_tables = new(ReadTables);

    /// <summary>Finds the one-sided sibling margins in the text of one XAML file.</summary>
    /// <param name="xaml">The text of the file, with its comments.</param>
    /// <param name="thicknesses">The thickness resources by key, or <see langword="null"/> for the ones of the product.</param>
    /// <param name="doubles">The double resources by key, or <see langword="null"/> for the ones of the product.</param>
    /// <returns>The findings in the order of the file.</returns>
    public static List<SpacingFinding> Scan(string xaml, IReadOnlyDictionary<string, string>? thicknesses = null, IReadOnlyDictionary<string, string>? doubles = null)
        => ScanAll(xaml, thicknesses, doubles).Findings;

    /// <summary>Finds the one-sided sibling margins of a file, and the ones that a comment with a reason exempts.</summary>
    /// <param name="xaml">The text of the file, with its comments.</param>
    /// <param name="thicknesses">The thickness resources by key, or <see langword="null"/> for the ones of the product.</param>
    /// <param name="doubles">The double resources by key, or <see langword="null"/> for the ones of the product.</param>
    /// <returns>The findings and the exemptions, in the order of the file.</returns>
    public static FileScan ScanAll(string xaml, IReadOnlyDictionary<string, string>? thicknesses = null, IReadOnlyDictionary<string, string>? doubles = null)
    {
        XDocument document = XDocument.Parse(xaml, LoadOptions.SetLineInfo);
        var findings = new List<SpacingFinding>();
        var exemptions = new List<SpacingFinding>();
        IReadOnlyDictionary<string, string> thicknessTable = thicknesses ?? s_tables.Value.Thicknesses;
        IReadOnlyDictionary<string, string> doubleTable = doubles ?? s_tables.Value.Doubles;

        foreach (XElement element in document.Descendants())
        {
            if (element.Parent is not { } parent || element.Name.LocalName.Contains('.', StringComparison.Ordinal))
                continue;

            if (!s_panels.Contains(parent.Name.LocalName) || Children(parent).Count() < 2)
                continue;

            if (ReadMargin(element, thicknessTable, doubleTable) is not { } margin || !IsOneSided(margin.Thickness))
                continue;

            var finding = new SpacingFinding(((IXmlLineInfo)element).LineNumber, element.Name.LocalName, parent.Name.LocalName, margin.Written);

            if (IsOptedOut(element))
                exemptions.Add(finding);
            else
                findings.Add(finding);
        }

        return new FileScan(findings, exemptions);
    }

    /// <summary>Scans every XAML file of the product.</summary>
    /// <returns>The scan by the path of the file relative to the repository root, for the files that have a finding or an exemption.</returns>
    public static SortedDictionary<string, FileScan> ScanProduct()
    {
        var result = new SortedDictionary<string, FileScan>(StringComparer.Ordinal);

        foreach (string path in SourceScanner.XamlPaths())
        {
            FileScan scan = ScanAll(File.ReadAllText(path));

            if (scan.Findings.Count > 0 || scan.Exemptions.Count > 0)
                result[RepoPaths.Relative(path)] = scan;
        }

        return result;
    }

    /// <summary>Tells whether a margin has non-zero sides on one axis only, and none that is negative.</summary>
    /// <param name="thickness">The margin as a thickness text: one, two or four numbers.</param>
    /// <returns><see langword="true"/> for a one-sided margin.</returns>
    public static bool IsOneSided(string thickness)
    {
        if (!TryParse(thickness, out double left, out double top, out double right, out double bottom))
            return false;

        if (left < 0.0 || top < 0.0 || right < 0.0 || bottom < 0.0)
            return false;

        bool horizontal = left > 0.0 || right > 0.0;
        bool vertical = top > 0.0 || bottom > 0.0;

        return horizontal != vertical;
    }

    private static IEnumerable<XElement> Children(XElement parent)
        => parent.Elements().Where(static child => !child.Name.LocalName.Contains('.', StringComparison.Ordinal));

    private static bool IsOptedOut(XElement element)
    {
        for (XNode? node = element.PreviousNode; node is not null; node = node.PreviousNode)
        {
            if (node is XText text && string.IsNullOrWhiteSpace(text.Value))
                continue;

            // The reason is required: "spacing-ok: an indent under the text of the check box".
            return node is XComment comment && comment.Value.Trim() is { } written && written.StartsWith(OptOut + ":", StringComparison.Ordinal) && written[(OptOut.Length + 1)..].Trim().Length > 0;
        }

        return false;
    }

    private static string ResolveThickness(string written, IReadOnlyDictionary<string, string> thicknesses)
    {
        string trimmed = written.Trim();

        if (!trimmed.StartsWith('{'))
            return trimmed;

        string[] parts = trimmed.Trim('{', '}').Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (parts is [("StaticResource" or "DynamicResource"), { } key] && thicknesses.TryGetValue(key, out string? value))
            return value;

        // A binding, a template binding or a resource that is no thickness of the product: nothing says what it is.
        return string.Empty;
    }

    // The margin of an element, as a thickness text and as written: the attribute, or the property element (<X.Margin>) with a Thickness or the text of one.
    private static (string Thickness, string Written)? ReadMargin(XElement element, IReadOnlyDictionary<string, string> thicknesses, IReadOnlyDictionary<string, string> doubles)
    {
        if (element.Attribute("Margin")?.Value is { } written)
            return (ResolveThickness(written, thicknesses), written);

        foreach (XElement property in element.Elements().Where(static child => child.Name.LocalName.EndsWith(".Margin", StringComparison.Ordinal)))
        {
            if (property.Elements().SingleOrDefault() is { } thickness && thickness.Name.LocalName == "Thickness")
            {
                // <Thickness>0,8,0,0</Thickness>: the text of a thickness.
                if (!thickness.HasAttributes && !thickness.HasElements && thickness.Value.Trim() is { Length: > 0 } thicknessText)
                    return (ResolveThickness(thicknessText, thicknesses), "<" + property.Name.LocalName + "> " + thicknessText);

                string left = ResolveDouble(thickness.Attribute("Left")?.Value, doubles);
                string top = ResolveDouble(thickness.Attribute("Top")?.Value, doubles);
                string right = ResolveDouble(thickness.Attribute("Right")?.Value, doubles);
                string bottom = ResolveDouble(thickness.Attribute("Bottom")?.Value, doubles);
                string text = left.Length == 0 || top.Length == 0 || right.Length == 0 || bottom.Length == 0 ? string.Empty : $"{left},{top},{right},{bottom}";

                return (text, "<" + property.Name.LocalName + "> " + string.Join(' ', thickness.Attributes().Select(static attribute => attribute.Name.LocalName + "=" + attribute.Value)));
            }

            if (!property.HasElements && property.Value.Trim() is { Length: > 0 } content)
                return (ResolveThickness(content, thicknesses), "<" + property.Name.LocalName + "> " + content);
        }

        return null;
    }

    // A side of a Thickness element: nothing is 0, a number is itself, a StaticResource of a Double is its value, and anything else cannot be read (an empty text).
    private static string ResolveDouble(string? written, IReadOnlyDictionary<string, string> doubles)
    {
        if (written is null)
            return "0";

        string trimmed = written.Trim();

        if (trimmed.StartsWith('{'))
        {
            string[] parts = trimmed.Trim('{', '}').Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            return parts is [("StaticResource" or "DynamicResource"), { } key] && doubles.TryGetValue(key, out string? value) ? value : string.Empty;
        }

        return double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? trimmed : string.Empty;
    }

    private static bool TryParse(string text, out double left, out double top, out double right, out double bottom)
    {
        left = top = right = bottom = 0.0;

        string[] parts = text.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var numbers = new double[parts.Length];

        for (int i = 0; i < parts.Length; i++)
        {
            if (!double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[i]))
                return false;
        }

        switch (numbers.Length)
        {
            case 1:
                left = top = right = bottom = numbers[0];
                return true;

            case 2:
                left = right = numbers[0];
                top = bottom = numbers[1];
                return true;

            case 4:
                (left, top, right, bottom) = (numbers[0], numbers[1], numbers[2], numbers[3]);
                return true;

            default:
                return false;
        }
    }

    // Every <Thickness x:Key="..."> and <sys:Double x:Key="..."> of the product: the metrics of DarkUI.WPF and what a host declares.
    private static (Dictionary<string, string> Thicknesses, Dictionary<string, string> Doubles) ReadTables()
    {
        var thicknesses = new Dictionary<string, string>(StringComparer.Ordinal);
        var doubles = new Dictionary<string, string>(StringComparer.Ordinal);
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";

        foreach (string path in SourceScanner.XamlPaths())
        {
            string text = File.ReadAllText(path);

            if (!text.Contains("<Thickness", StringComparison.Ordinal) && !text.Contains(":Double", StringComparison.Ordinal))
                continue;

            foreach (XElement entry in XDocument.Parse(text).Descendants().Where(static element => element.Name.LocalName is "Thickness" or "Double"))
            {
                if (entry.Attribute(x + "Key")?.Value is not { } key)
                    continue;

                if (entry.Name.LocalName == "Thickness")
                    thicknesses[key] = entry.Value.Trim();
                else
                    doubles[key] = entry.Value.Trim();
            }
        }

        return (thicknesses, doubles);
    }
}
