using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Xml;
using System.Xml.Linq;
using DarkUI.WPF.Theming;
using R8Codemod;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// The scans of the host guard tests (R8 plan, section 2.2): each finds one old form in the XAML and C# of the hosts and returns the counts by project
/// and file, which <see cref="HostRatchets"/> compares with its ceilings.
/// </summary>
internal static partial class HostScans
{
    /// <summary>The controls that DarkUI.WPF themes with one chrome (the primitives of the corner radius rule).</summary>
    private static readonly HashSet<string> s_radiusPrimitives = new(StringComparer.Ordinal)
    {
        "Button", "ToggleButton", "RepeatButton", "RadioButton", "TextBox", "PasswordBox", "ComboBox", "CheckBox", "ScrollBar", "Thumb", "ListBoxItem"
    };

    /// <summary>The controls whose template DarkUI.WPF owns: a host template for one of them is a copy that drifts from the theme.</summary>
    private static readonly HashSet<string> s_templatedPrimitives = new(StringComparer.Ordinal)
    {
        "ButtonBase", "Button", "ToggleButton", "RepeatButton", "RadioButton", "CheckBox", "TextBox", "PasswordBox", "ComboBox", "ComboBoxItem", "ScrollBar",
        "Thumb", "ListBox", "ListBoxItem", "TreeView", "TreeViewItem", "GroupBox", "TabControl", "TabItem", "MenuItem", "ProgressBar", "Slider", "DataGridRow",
        "DataGridCell", "DataGridColumnHeader", "Expander", "ToolBar", "StatusBar", "ScrollViewer", "GridSplitter"
    };

    private static readonly HashSet<string> s_colourProperties = new(StringComparer.Ordinal)
    {
        "Background", "Foreground", "BorderBrush", "Fill", "Stroke", "Color", "OpacityMask", "Brush", "CaretBrush", "SelectionBrush", "SelectionTextBrush"
    };

    private static readonly Lazy<HashSet<string>> s_colourNames = new(static () =>
        typeof(Colors).GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Select(static property => property.Name)
            .Where(static name => !string.Equals(name, "Transparent", StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal));

    /// <summary>The reads of the old alias keys (<c>HostAliasReadTests</c>): resource references in XAML and string literals in C#.</summary>
    public static SortedDictionary<string, SortedDictionary<string, int>> AliasReads(IEnumerable<(string Project, SourceFile File)>? files = null)
    {
        var aliases = TokenTable.Instance.Aliases.Select(static alias => alias.Key).ToHashSet(StringComparer.Ordinal);

        return CountKeys(files, key => aliases.Contains(key));
    }

    /// <summary>The reads of the opaque overlay pair and of the hover, press and checked opacities (<c>HostOverlayPairTests</c>).</summary>
    public static SortedDictionary<string, SortedDictionary<string, int>> OverlayPairReads(IEnumerable<(string Project, SourceFile File)>? files = null)
        => CountKeys(files, static key => OverlayPairKeys.IsMatch(key));

    /// <summary>The <c>{x:Static Defaults.X}</c> uses in XAML and the <c>Defaults.X</c> reads in C#, except <c>CurrentTheme</c> (<c>HostDefaultsStaticTests</c>).</summary>
    public static SortedDictionary<string, SortedDictionary<string, int>> DefaultsReads(IEnumerable<(string Project, SourceFile File)>? files = null)
    {
        var table = HostProjects.NewTable();

        foreach ((string project, SourceFile file) in files ?? HostProjects.HostFiles())
        {
            int count;

            if (file.IsXaml)
                count = XamlDefaultsUse().Count(file.Code);
            else if (file.Code.Contains("DarkUI.WPF", StringComparison.Ordinal))
                count = CSharpDefaultsRead().Count(file.Code);
            else
                continue;

            Add(table, project, file, count);
        }

        return table;
    }

    /// <summary>The reads of the theme enum, its change event and the base theme of the current definition in C# (<c>HostThemeIdentityTests</c>).</summary>
    public static SortedDictionary<string, SortedDictionary<string, int>> ThemeIdentityReads(IEnumerable<(string Project, SourceFile File)>? files = null)
    {
        var table = HostProjects.NewTable();

        foreach ((string project, SourceFile file) in (files ?? HostProjects.HostFiles()).Where(static pair => !pair.File.IsXaml))
            Add(table, project, file, ThemeIdentityRead().Count(file.Code));

        return table;
    }

    /// <summary>A colour read of a host C# file: where it is and what it says.</summary>
    public sealed record CSharpColourRead(string Project, string File, int Line, string Text);

    /// <summary>
    /// The colour reads of the host C# files that draw with WPF colours: <c>Color.FromRgb</c> and <c>Color.FromArgb</c> with constant arguments (not a colour
    /// derived from a token), <c>Colors.X</c> and <c>Brushes.X</c> with the name of a colour, and hex strings, except the transparent ones
    /// (<c>HostCSharpColourTests</c>). A file is one of those when it uses <c>System.Windows.Media</c> or DarkUI.WPF, so the WinForms code with
    /// <c>System.Drawing</c> colours is not counted.
    /// </summary>
    public static List<CSharpColourRead> CSharpColourReads(IEnumerable<(string Project, SourceFile File)>? files = null)
    {
        var found = new List<CSharpColourRead>();

        foreach ((string project, SourceFile file) in (files ?? HostProjects.HostFiles()).Where(static pair => !pair.File.IsXaml))
        {
            if (!file.Code.Contains("System.Windows.Media", StringComparison.Ordinal) && !file.Code.Contains("DarkUI.WPF", StringComparison.Ordinal))
                continue;

            foreach (Match match in CSharpColourLiteral().Matches(file.Code))
            {
                if (IsColourRead(match.Value))
                    found.Add(new CSharpColourRead(project, file.RelativePath, file.LineOf(match.Index), match.Value));
            }
        }

        return found;
    }

    /// <summary>The colour reads of the host C# files by project and file (see <see cref="CSharpColourReads"/>).</summary>
    public static SortedDictionary<string, SortedDictionary<string, int>> CSharpColourLiterals(IEnumerable<(string Project, SourceFile File)>? files = null)
    {
        var table = HostProjects.NewTable();

        foreach (CSharpColourRead read in CSharpColourReads(files))
            table[read.Project][read.File] = table[read.Project].GetValueOrDefault(read.File) + 1;

        return table;
    }

    // Colors.X and Brushes.X count only when X is the name of a colour: Colors.Brightness of the form colours of the editor is not one.
    private static bool IsColourRead(string text)
    {
        int dot = text.IndexOf('.', StringComparison.Ordinal);

        if (dot < 0 || text.StartsWith("Color.", StringComparison.Ordinal) || text[0] == '"')
            return true;

        return s_colourNames.Value.Contains(text[(dot + 1)..]);
    }

    /// <summary>Non-zero literal corner radii of the host XAML that sit in a style or template of a primitive (<c>HostCornerRadiusTests</c>, lock-in).</summary>
    public static SortedDictionary<string, SortedDictionary<string, int>> PrimitiveCornerRadii(IEnumerable<(string Project, SourceFile File)>? files = null)
        => CountRadii(files, primitive: true);

    /// <summary>Non-zero literal corner radii of the host XAML anywhere else: frames, badges, chips and tiles (<c>HostCornerRadiusTests</c>, ratchet).</summary>
    public static SortedDictionary<string, SortedDictionary<string, int>> OtherCornerRadii(IEnumerable<(string Project, SourceFile File)>? files = null)
        => CountRadii(files, primitive: false);

    /// <summary>A host <c>ControlTemplate</c> for a control that DarkUI.WPF themes: the file, the target and the number of templates.</summary>
    public static SortedDictionary<(string File, string Target), int> LocalTemplates(IEnumerable<(string Project, SourceFile File)>? files = null)
    {
        var found = new SortedDictionary<(string File, string Target), int>(Comparer<(string File, string Target)>.Create(
            static (a, b) => string.CompareOrdinal($"{a.File}|{a.Target}", $"{b.File}|{b.Target}")));

        foreach ((_, SourceFile file) in (files ?? HostProjects.HostFiles()).Where(static pair => pair.File.IsXaml))
        {
            if (Parse(file) is not { } document)
                continue;

            foreach (XElement template in document.Descendants().Where(static element => element.Name.LocalName == "ControlTemplate"))
            {
                string? target = TargetOf(template);

                if (target is null || !s_templatedPrimitives.Contains(target))
                    continue;

                (string, string) key = (file.RelativePath, target);

                found[key] = found.GetValueOrDefault(key) + 1;
            }
        }

        return found;
    }

    /// <summary>A colour literal of a host XAML file: where it is, its value and the name of the element that carries it.</summary>
    public sealed record ColourLiteral(string Project, string File, int Line, string Value, string Element);

    /// <summary>The colour literals of the host XAML: the hex values and the named colours, with their lines (<c>HostChromeLiteralTests</c>).</summary>
    public static List<ColourLiteral> ColourLiterals(IEnumerable<(string Project, SourceFile File)>? files = null)
    {
        var found = new List<ColourLiteral>();

        foreach ((string project, SourceFile file) in (files ?? HostProjects.HostFiles()).Where(static pair => pair.File.IsXaml))
        {
            if (Parse(file) is not { } document)
                continue;

            foreach (XElement element in document.Descendants())
            {
                string? setterProperty = element.Name.LocalName == "Setter" ? PropertyName(element.Attribute("Property")?.Value) : null;

                foreach (XAttribute attribute in element.Attributes().Where(static attribute => !attribute.IsNamespaceDeclaration))
                {
                    string value = attribute.Value.Trim();
                    bool colourProperty = s_colourProperties.Contains(attribute.Name.LocalName)
                        || (attribute.Name.LocalName == "Value" && setterProperty is not null && s_colourProperties.Contains(setterProperty));

                    if (HexColour().IsMatch(value) || (colourProperty && s_colourNames.Value.Contains(value)))
                        found.Add(new ColourLiteral(project, file.RelativePath, LineOf(attribute), value, element.Name.LocalName));
                }

                if (element.Name.LocalName is "Color" or "SolidColorBrush" && !element.HasElements && HexColour().IsMatch(element.Value.Trim()))
                    found.Add(new ColourLiteral(project, file.RelativePath, LineOf(element), element.Value.Trim(), element.Name.LocalName));
            }
        }

        return found;
    }

    private static SortedDictionary<string, SortedDictionary<string, int>> CountKeys(
        IEnumerable<(string Project, SourceFile File)>? files, Func<string, bool> isCounted)
    {
        var table = HostProjects.NewTable();

        foreach ((string project, SourceFile file) in files ?? HostProjects.HostFiles())
            Add(table, project, file, ResourceKeyReads.ReadKeys(file).Count(isCounted));

        return table;
    }

    private static SortedDictionary<string, SortedDictionary<string, int>> CountRadii(IEnumerable<(string Project, SourceFile File)>? files, bool primitive)
    {
        var table = HostProjects.NewTable();

        foreach ((string project, SourceFile file) in (files ?? HostProjects.HostFiles()).Where(static pair => pair.File.IsXaml))
        {
            if (Parse(file) is not { } document)
                continue;

            int count = 0;

            foreach (XElement owner in document.Descendants())
            {
                foreach (string value in RadiusLiterals(owner))
                {
                    string? target = NearestTarget(owner);
                    bool inPrimitive = target is not null && s_radiusPrimitives.Contains(target);

                    if (inPrimitive == primitive && IsNonZero(value))
                        count++;
                }
            }

            Add(table, project, file, count);
        }

        return table;
    }

    // A CornerRadius attribute of an element, or a Setter whose property is a corner radius (Border.CornerRadius, CornerRadius).
    private static IEnumerable<string> RadiusLiterals(XElement element)
    {
        if (element.Attribute("CornerRadius") is { } attribute)
            yield return attribute.Value;

        if (element.Name.LocalName == "Setter" && PropertyName(element.Attribute("Property")?.Value) == "CornerRadius" && element.Attribute("Value") is { } value)
            yield return value.Value;
    }

    private static bool IsNonZero(string value)
    {
        string text = value.Trim();

        if (text.StartsWith('{'))
            return false;

        return text.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries)
            .Any(static part => double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) && number > 0.0);
    }

    // The target of the nearest style or template above an element, with the element itself included.
    private static string? NearestTarget(XElement element)
    {
        foreach (XElement owner in element.AncestorsAndSelf())
        {
            if (owner.Name.LocalName is not ("Style" or "ControlTemplate"))
                continue;

            if (TargetOf(owner) is { } target)
                return target;
        }

        return null;
    }

    // The TargetType of a style or template; a template without one takes the target of the style that holds it.
    private static string? TargetOf(XElement element)
    {
        foreach (XElement owner in element.AncestorsAndSelf())
        {
            if (owner.Name.LocalName is not ("Style" or "ControlTemplate"))
                continue;

            if (owner.Attribute("TargetType") is { } target)
                return TypeName(target.Value);
        }

        return null;
    }

    private static string TypeName(string value)
    {
        string text = value.Trim().TrimStart('{').TrimEnd('}');

        if (text.StartsWith("x:Type", StringComparison.Ordinal))
            text = text["x:Type".Length..];

        text = text.Trim();

        int colon = text.IndexOf(':', StringComparison.Ordinal);

        return colon >= 0 ? text[(colon + 1)..] : text;
    }

    private static string? PropertyName(string? property)
    {
        if (property is null)
            return null;

        int dot = property.LastIndexOf('.');

        return dot >= 0 ? property[(dot + 1)..] : property;
    }

    /// <summary>The host XAML files that are not well-formed XML: a scan skips them, so a test lists them.</summary>
    public static IReadOnlyList<string> UnparsableXaml()
        => [.. HostProjects.HostFiles().Where(static pair => pair.File.IsXaml && Parse(pair.File) is null).Select(static pair => pair.File.RelativePath)];

    private static XElement? Parse(SourceFile file)
    {
        try
        {
            return XDocument.Parse(file.Code, LoadOptions.SetLineInfo).Root;
        }
        catch (XmlException)
        {
            return null;
        }
    }

    private static int LineOf(XObject node)
        => node is IXmlLineInfo info && info.HasLineInfo() ? info.LineNumber : 0;

    private static void Add(SortedDictionary<string, SortedDictionary<string, int>> table, string project, SourceFile file, int count)
    {
        if (count > 0)
            table[project][file.RelativePath] = count;
    }

    [GeneratedRegex(@"\{\s*x:Static\s+\w+:Defaults\.\w+\s*\}")]
    private static partial Regex XamlDefaultsUse();

    [GeneratedRegex(@"\bDefaults\.(?!CurrentTheme\b)\w+")]
    private static partial Regex CSharpDefaultsRead();

    [GeneratedRegex(@"\bDefaults\.CurrentTheme\b|\bThemeManager\.ThemeChanged\b|\bTheme\.(?:Dark|Black|Light|WinRoomEdit)\b|\.BaseTheme\b")]
    private static partial Regex ThemeIdentityRead();

    // A FromRgb or FromArgb counts only with constant arguments: a colour derived from a token (an alpha over the channels of a token colour) is not a literal.
    [GeneratedRegex(@"\bColor\.From(?:Rgb|Argb|ScRgb)\(\s*(?:\(byte\)\s*)?[-+]?(?:0x[0-9A-Fa-f]+|\d+(?:\.\d+)?f?)\s*(?:,\s*(?:\(byte\)\s*)?[-+]?(?:0x[0-9A-Fa-f]+|\d+(?:\.\d+)?f?)\s*)*\)|\b(?:Colors|Brushes)\.(?!Transparent\b)[A-Z]\w*|""#(?:[0-9A-Fa-f]{8}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{3,4})""")]
    private static partial Regex CSharpColourLiteral();

    [GeneratedRegex(@"^#(?:[0-9A-Fa-f]{8}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{3,4})$")]
    private static partial Regex HexColour();
}
