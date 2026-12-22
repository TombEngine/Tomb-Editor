using System.Globalization;
using System.Xml.Linq;
using TombLib.Icons;

namespace TombLib.Test;

/// <summary>
/// Keeps the icons one set: the rules of the section "Drawing icons" in the README of the icon pipeline.
/// </summary>
[TestClass]
public class IconStyleTests
{
    private const string Prefix = "TombLib.Icons.Svg.";
    private const double SecondTone = 0.55;
    private const double MinimumMargin = 0.5;

    // A drawing that is not part of the set: the marks of the programs, and patterns that fill their whole view box.
    private static readonly HashSet<string> s_ownArtwork =
    [
        "Misc/TE_icon", "Misc/WT",
        "Misc/TransparentBackground", "Misc/DarkUI/grip", "Misc/DarkUI/grip_fill"
    ];

    // The curves of the transform charts are 75 units wide and shown smaller than they are drawn.
    private const string ChartFolder = "Actions/Transform/";

    // The eyes of the monkey are dots, drawn as the round ends of a short line.
    private static readonly Dictionary<string, double> s_dotWidths = new() { ["Sectortype/Monkey"] = 1.5 };

    private static readonly HashSet<string> s_elements =
    [
        "svg", "g", "path", "rect", "circle", "ellipse", "line", "polyline", "polygon", "defs", "linearGradient", "radialGradient", "stop"
    ];

    private static readonly HashSet<string> s_forbiddenAttributes = ["style", "class", "mask", "filter", "clip-path"];

    [TestMethod]
    public void EveryIcon_IsSimpleSvg()
        => AssertNone(from icon in ReadIcons()
                      from element in icon.Svg.DescendantsAndSelf()
                      let attribute = element.Attributes().FirstOrDefault(static attribute => s_forbiddenAttributes.Contains(attribute.Name.LocalName))
                      where !s_elements.Contains(element.Name.LocalName) || attribute is not null
                      select $"{icon.Id}: {element.Name.LocalName} {attribute}");

    // An icon is shown at the size of its view box, and an icon of 16 units that is shown at 24 pixels has a line of 1.5 pixels, so an icon of 24 units has a line of 1.5 units.
    [TestMethod]
    public void EveryIcon_HasOneLineWidth()
        => AssertNone(from icon in ReadStyledIcons()
                      where !icon.Id.StartsWith(ChartFolder, StringComparison.Ordinal)
                      let expected = ReadViewBoxWidth(icon.Svg) / 16.0
                      from width in ReadNumbers(icon.Svg, "stroke-width")
                      where width != expected && !(s_dotWidths.TryGetValue(icon.Id, out double dot) && width == dot)
                      select $"{icon.Id}: a line of {width}, not {expected}");

    [TestMethod]
    public void EveryIcon_HasOneSecondTone_ForFilledAreasOnly()
        => AssertNone(from icon in ReadStyledIcons()
                      let lines = ReadNumbers(icon.Svg, "stroke-opacity").Concat(ReadNumbers(icon.Svg, "opacity")).Select(static value => $"a translucent line or part ({value})")
                      let areas = ReadNumbers(icon.Svg, "fill-opacity").Where(static value => value != SecondTone).Select(static value => $"an area of {value}")
                      from fault in lines.Concat(areas)
                      select $"{icon.Id}: {fault}");

    // The bitmaps of the largest bucket show what is drawn, whatever the elements and transforms are.
    [TestMethod]
    public void EveryIcon_KeepsAMarginToItsEdge()
        => AssertNone(from icon in ReadStyledIcons()
                      where !icon.Id.StartsWith(ChartFolder, StringComparison.Ordinal)
                      let margin = MeasureMargin(icon)
                      where margin < MinimumMargin
                      select string.Create(CultureInfo.InvariantCulture, $"{icon.Id}: {margin:0.00} units"));

    private static double MeasureMargin((string Id, XElement Svg) icon)
    {
        IconBucket bucket = IconBitmaps.LoadBucket(IconId.Parse(icon.Id), 4);
        int margin = bucket.Width;

        for (int y = 0; y < bucket.Height; y++)
        {
            for (int x = 0; x < bucket.Width; x++)
            {
                if (bucket.AlphaAt(x, y) >= 128)
                    margin = Math.Min(margin, Math.Min(Math.Min(x, y), Math.Min(bucket.Width - 1 - x, bucket.Height - 1 - y)));
            }
        }

        return margin * ReadViewBoxWidth(icon.Svg) / bucket.Width;
    }

    private static double ReadViewBoxWidth(XElement svg)
        => double.Parse(svg.Attribute("viewBox")!.Value.Split(' ')[2], CultureInfo.InvariantCulture);

    private static IEnumerable<double> ReadNumbers(XElement svg, string attribute)
        => svg.DescendantsAndSelf().Attributes(attribute).Select(static value => double.Parse(value.Value, CultureInfo.InvariantCulture));

    // The black "_neg" copies of the sector icons are recolored drawings that go away, so they are not checked.
    private static IEnumerable<(string Id, XElement Svg)> ReadStyledIcons()
        => ReadIcons().Where(static icon => !s_ownArtwork.Contains(icon.Id) && !icon.Id.EndsWith("_neg", StringComparison.Ordinal));

    private static List<(string Id, XElement Svg)> ReadIcons()
    {
        var assembly = typeof(IconSources).Assembly;
        List<(string Id, XElement Svg)> icons = [];

        foreach (string resource in assembly.GetManifestResourceNames().Where(static name => name.StartsWith(Prefix, StringComparison.Ordinal)))
        {
            using Stream stream = assembly.GetManifestResourceStream(resource)!;

            icons.Add((resource[Prefix.Length..^4].Replace('.', '/'), XDocument.Load(stream).Root!));
        }

        Assert.IsTrue(icons.Count > 0, "No icon was found.");

        return icons;
    }

    private static void AssertNone(IEnumerable<string> faults)
        => Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, faults));
}
