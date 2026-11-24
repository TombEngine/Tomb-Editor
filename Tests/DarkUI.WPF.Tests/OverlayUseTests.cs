using System.Text.RegularExpressions;
using System.Xml.Linq;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The hover and press brushes of the palettes are overlays (plan, section 2.2 and 3.1): <c>Brush_HoverHighlight</c> is plain white on
/// Dark and <c>Brush_PressHighlight</c> is plain black, meant to be painted at the <c>Opacity_*</c> of the state over a control. Used as
/// a background without that opacity they paint a solid block, which is the white hover and the black press of findings D1 and D4. The
/// scan fails on every such use, except the allow-list.
/// </summary>
[TestClass]
public class OverlayUseTests
{
    private static readonly string[] s_overlayKeys = ["Brush_HoverHighlight", "Brush_PressHighlight", "Color_HoveredHighlight", "Color_PressedHighlight"];

    // The properties that paint with the value. A brush reference in any of them needs the opacity of an overlay.
    private static readonly string[] s_paintingProperties = ["Background", "BorderBrush", "Foreground", "Fill", "Stroke", "Color", "OpacityMask"];

    private static readonly string[] s_palettes =
    [
        "DarkUI/DarkUI.WPF/Dictionaries/DarkColors.xaml",
        "DarkUI/DarkUI.WPF/Dictionaries/BlackColors.xaml",
        "DarkUI/DarkUI.WPF/Dictionaries/LightColors.xaml",
        "DarkUI/DarkUI.WPF/ClassicRoomEdit/ClassicColors.xaml"
    ];

    private static readonly Regex s_overlayReference = new(
        @"\{\s*(?:DynamicResource|StaticResource)\s+(?<key>" + string.Join('|', s_overlayKeys) + @")\s*\}",
        RegexOptions.Compiled);

    private static readonly Regex s_cSharpReference = new(@"""(?<key>" + string.Join('|', s_overlayKeys) + @")""", RegexOptions.Compiled);

    /// <summary>
    /// The uses of an overlay brush without the opacity of an overlay, as they are in this tree: <c>path|key|property</c> with the number of
    /// places. The parallel bug-fix work moved the four white hover sites (the result lists and group headers of Find in Files, References
    /// and Problems, and the Command Center hover) to <c>Workbench_FlatHoverBrush</c>; the black press of the Command Center box is still
    /// here. The list may only shrink.
    /// </summary>
    private static readonly Dictionary<string, (int Count, string Cause)> AllowedMisuse = new(StringComparer.Ordinal)
    {
        ["TombIDE/TombIDE.ScriptingStudio/Workbench/CommandCenterBox.xaml|Brush_PressHighlight|Background"] =
            (1, "The pressed state of the Command Center box paints solid black (finding D1). It is restyled with the SearchBox chrome in phase 4a; the hover was fixed on the other branch.")
    };

    [TestMethod]
    public void NoOverlayBrush_IsPaintedWithoutTheOpacityOfAnOverlay_ExceptTheAllowList()
    {
        var found = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var lines = new Dictionary<string, List<int>>(StringComparer.Ordinal);

        foreach (SourceFile file in SourceScanner.Files.Where(file => !s_palettes.Contains(file.RelativePath, StringComparer.Ordinal)))
        {
            foreach ((string id, int line) in file.IsXaml ? ScanXaml(file) : ScanCSharp(file))
            {
                found[id] = found.GetValueOrDefault(id) + 1;

                if (!lines.TryGetValue(id, out List<int>? list))
                    lines[id] = list = [];

                list.Add(line);
            }
        }

        var problems = new List<string>();

        foreach ((string id, int count) in found)
        {
            if (!AllowedMisuse.TryGetValue(id, out (int Count, string Cause) allowed))
                problems.Add($"{id} (line {string.Join(", ", lines[id])}) paints an overlay brush as a solid colour. Use the translucent Workbench_FlatHoverBrush, or paint the overlay with Opacity=\"{{DynamicResource Opacity_HoveredHighlight}}\" (or the pressed one).");
            else if (allowed.Count != count)
                problems.Add($"{id} has {count} such use(s) now and the allow-list says {allowed.Count} (line {string.Join(", ", lines[id])}).");
        }

        foreach (string id in AllowedMisuse.Keys.Where(id => !found.ContainsKey(id)))
            problems.Add($"{id} is on the allow-list but is no longer a misuse: remove it from AllowedMisuse.");

        Assert.AreEqual(0, problems.Count, "Overlay brushes painted without their opacity:" + Environment.NewLine + string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void TheScan_SeesTheOverlaysOfDarkUi_AndTellsThemFromTheMisuse()
    {
        // The DarkUI templates paint these brushes correctly, at an opacity. The scan has to see them as overlays, or it would pass by finding nothing.
        int overlays = 0;

        foreach (SourceFile file in SourceScanner.FilesBelow("DarkUI/DarkUI.WPF/Styles").Where(static file => file.IsXaml))
        {
            XElement root = Parse(file);

            overlays += root.DescendantsAndSelf().Count(static element => element.Attributes().Any(static attribute => s_overlayReference.IsMatch(attribute.Value)) && element.Attribute("Opacity") is not null);
        }

        Assert.IsTrue(overlays >= 20, $"The scan sees {overlays} overlays in the DarkUI styles; there are more than 20.");

        // A hover painted as a solid background is a misuse, an overlay with an opacity is not.
        var misuse = XElement.Parse("<Border Background=\"{DynamicResource Brush_HoverHighlight}\" />");
        var overlay = XElement.Parse("<Border Background=\"{DynamicResource Brush_HoverHighlight}\" Opacity=\"{DynamicResource Opacity_HoveredHighlight}\" />");

        Assert.AreEqual(1, FindMisuse(misuse).Count());
        Assert.AreEqual(0, FindMisuse(overlay).Count());
        Assert.AreEqual(1, FindMisuse(XElement.Parse("<Setter Property=\"Background\" Value=\"{DynamicResource Brush_PressHighlight}\" />")).Count());
    }

    private static IEnumerable<(string Id, int Line)> ScanXaml(SourceFile file)
    {
        XElement root = Parse(file);

        foreach ((string key, string property, int line) in FindMisuse(root))
            yield return ($"{file.RelativePath}|{key}|{property}", line);
    }

    private static IEnumerable<(string Id, int Line)> ScanCSharp(SourceFile file)
    {
        foreach (Match match in s_cSharpReference.Matches(file.Code))
            yield return ($"{file.RelativePath}|{match.Groups["key"].Value}|code", file.LineOf(match.Index));
    }

    private static XElement Parse(SourceFile file)
        => XDocument.Parse(file.Code, LoadOptions.SetLineInfo).Root!;

    private static IEnumerable<(string Key, string Property, int Line)> FindMisuse(XElement root)
    {
        foreach (XElement element in root.DescendantsAndSelf())
        {
            int line = ((System.Xml.IXmlLineInfo)element).HasLineInfo() ? ((System.Xml.IXmlLineInfo)element).LineNumber : 0;

            // A Setter paints with its Value, and cannot carry the opacity of an overlay.
            if (element.Name.LocalName == "Setter" && element.Attribute("Property")?.Value is { } property && s_paintingProperties.Contains(property)
                && element.Attribute("Value")?.Value is { } value && s_overlayReference.Match(value) is { Success: true } setterMatch)
            {
                yield return (setterMatch.Groups["key"].Value, property, line);

                continue;
            }

            foreach (XAttribute attribute in element.Attributes().Where(attribute => s_paintingProperties.Contains(attribute.Name.LocalName)))
            {
                Match match = s_overlayReference.Match(attribute.Value);

                if (match.Success && element.Attribute("Opacity") is null)
                    yield return (match.Groups["key"].Value, attribute.Name.LocalName, line);
            }
        }
    }
}
