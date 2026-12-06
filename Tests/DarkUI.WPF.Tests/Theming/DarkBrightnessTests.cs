using DarkUI.WPF.Dictionaries;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUiColors = DarkUI.WPF.Config.Colors;

namespace DarkUI.WPF.Tests.Theming;

/// <summary>
/// The brightness option of Dark moves the code-built dictionary the way the code-behind of <c>DarkColors.xaml</c> moved the old keys
/// (rework step R3c): at 0.7 every key of the snapshot has the colour that the old code gave it. The refined A Dark (R7) changed the border
/// and the hover overlay tokens, which <c>DarkColors.xaml</c> still has in their old form; the keys that differ from it by design are
/// found by comparing the built and the old palette without the option, and for those the built dictionary is compared with the plain
/// built-in value instead (the brightness moves a border to the same colour in both, and does not touch a hover overlay).
/// </summary>
[TestClass]
public class DarkBrightnessTests
{
    [TestMethod]
    public void Brightness07_GivesTheColoursOfTheOldCodeBehind()
    {
        var failures = new List<string>();
        int moved = 0;
        int refined = 0;

        DarkUiTestHost.Run(() =>
        {
            float before = DarkUiColors.Brightness;
            var oldPlain = ReferencePalette.Describe(new DarkColors());

            try
            {
                DarkUiColors.Brightness = 0.7f;

                var plain = ReferencePalette.Describe(ThemeDictionaryBuilder.Build(Theme.Dark, TokenTable.Instance, false));
                var old = ReferencePalette.Describe(new DarkColors());
                var built = ReferencePalette.Describe(ThemeDictionaryBuilder.Build(Theme.Dark));

                foreach (string key in PaletteSnapshot.ReadSnapshot(Theme.Dark).Keys)
                {
                    bool isRefined = !string.Equals(oldPlain[key], plain[key], StringComparison.Ordinal);

                    if (isRefined)
                        refined++;

                    if (!built.TryGetValue(key, out string? actual))
                        failures.Add($"{key} is missing from the built dictionary.");
                    else if (isRefined && !string.Equals(old[key], actual, StringComparison.Ordinal) && !string.Equals(plain[key], actual, StringComparison.Ordinal))
                        failures.Add($"{key} is {actual} in the built dictionary, {old[key]} in the old code and {plain[key]} without the option (refined key).");
                    else if (!isRefined && !string.Equals(old[key], actual, StringComparison.Ordinal))
                        failures.Add($"{key} is {actual} in the built dictionary, {old[key]} in the old code.");

                    if (!string.Equals(old[key], plain[key], StringComparison.Ordinal))
                        moved++;
                }
            }
            finally
            {
                DarkUiColors.Brightness = before;
            }
        });

        Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
        Assert.IsTrue(refined > 0 && refined < 40, $"{refined} keys differ from DarkColors.xaml by design (the refined A border and hover tokens and their aliases).");
        Assert.IsTrue(moved > 30, $"Only {moved} keys moved with the brightness, so the test proves little.");
    }

    [TestMethod]
    public void WithoutBrightness_TheBuiltDictionaryIsTheBuiltInPalette()
    {
        DarkUiTestHost.Run(() =>
        {
            Assert.IsFalse(DarkUiColors.HasBrightnessChanged);

            var plain = ReferencePalette.Describe(ThemeDictionaryBuilder.Build(Theme.Dark, TokenTable.Instance, false));
            var built = ReferencePalette.Describe(ThemeDictionaryBuilder.Build(Theme.Dark));

            CollectionAssert.AreEqual(plain.ToList(), built.ToList());
        });
    }
}
