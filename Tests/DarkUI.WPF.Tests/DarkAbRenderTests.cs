using System.IO;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The gallery of the Dark A/B render (plan, section 3.3). The comparison itself runs outside the test process, from two builds of
/// DarkUI.WPF (<c>Scripts/Compare-DarkRender.ps1</c>); these tests keep the gallery itself fit for it.
/// </summary>
[TestClass]
public class DarkAbRenderTests
{
    [TestMethod]
    public void TheGallery_DrawsTheSameBytesTwiceInOneProcess()
    {
        // A gallery that is not repeatable on one machine could never be compared across two builds.
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            byte[] first = ImageFiles.ReadPixels(AbGallery.Render(theme));
            byte[] second = ImageFiles.ReadPixels(AbGallery.Render(theme));

            Assert.IsTrue(first.AsSpan().SequenceEqual(second), $"The gallery of {theme} differs between two renders in the same process.");
        }
    }

    [TestMethod]
    public void TheGallery_IsWrittenWhereTheComparisonReadsIt()
    {
        string folder = Environment.GetEnvironmentVariable("DARKUI_AB_OUTPUT") is { Length: > 0 } custom
            ? custom
            : Path.Combine(RepoPaths.Artifacts, "ab", "tests");

        IReadOnlyList<string> paths = AbGallery.RenderTo(folder, AbGallery.DefaultThemes);

        Assert.AreEqual(AbGallery.DefaultThemes.Length, paths.Count);

        foreach (string path in paths)
            Assert.IsTrue(new FileInfo(path).Length > 1000, path + " is empty.");
    }

    [TestMethod]
    public void TheGallery_ShowsTextWhereThePixelGoldenDoesNot()
    {
        // The A/B render exists for what the text-free goldens leave out, so the two must differ on a primitive that takes text.
        byte[] withText = ImageFiles.ReadPixels(AbGallery.Render(Theme.Dark));
        byte[] textFree = DarkUiTestHost.Run(() => ImageFiles.ReadPixels(PixelSheet.Draw(PixelMode.TextFree).Image));

        Assert.IsFalse(withText.AsSpan().SequenceEqual(textFree), "The gallery draws no text.");
    }
}
