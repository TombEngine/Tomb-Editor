using System.IO;
using TestSupport;
using TombEditor.Features.Toolbar;

namespace TombEditor.Tests.Surfaces;

/// <summary>
/// The toolbar of the editor draws single-color line icons. The severity icons take their colors from the palette (a <c>data-token</c> attribute in the SVG); they belong to
/// messages and diagnostics, and one of them on the toolbar stands out from every other button.
/// </summary>
[TestClass]
public class ToolbarIconStyleTests
{
    private static readonly string s_svgFolder = Path.Combine(Golden.RepositoryRoot, "TombLib", "TombLib.Icons", "Svg");

    [TestMethod]
    public void EveryToolbarIcon_IsASingleColorLineIcon()
    {
        var colored = new List<string>();

        foreach (string token in ToolbarButtonRegistry.AllTokens)
        {
            Assert.IsTrue(ToolbarButtonRegistry.TryGet(token, out ToolbarButtonSpec spec), token);

            string path = Path.Combine(s_svgFolder, spec.Icon.Replace('/', Path.DirectorySeparatorChar) + ".svg");

            Assert.IsTrue(File.Exists(path), $"{token}: the icon {spec.Icon} exists.");

            if (File.ReadAllText(path).Contains("data-token", StringComparison.Ordinal))
                colored.Add($"{token}: {spec.Icon}");
        }

        Assert.AreEqual(0, colored.Count, "Toolbar buttons with a palette-colored icon: " + string.Join(", ", colored));
    }

    [TestMethod]
    public void TheIllegalSlopesToggle_ShowsTheOutlinedWarningTriangle()
    {
        Assert.IsTrue(ToolbarButtonRegistry.TryGet("DrawIllegalSlopes", out ToolbarButtonSpec spec));
        Assert.AreEqual("General/Warning", spec.Icon);
    }
}
