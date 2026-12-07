using DarkUI.WPF;
using DarkUI.WPF.Theming;
using Nickelony.Toolkit.ColorPicker.Wpf;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using TestSupport;
using TombLib.WPF.Theming;

namespace TombLib.Theming.Wpf.Tests;

/// <summary>
/// The colour keys of the colour picker of the Toolkit (R9 slice X3, T6): <c>ToolkitColorPickerStyle.xaml</c> maps each key onto a palette token or the key is left
/// to the package on purpose, as <c>ThemeBridgeCoverageTests</c> of the Workbench does for the other packages.
/// </summary>
[TestClass]
public class ToolkitColorPickerStyleTests
{
    // The keys that the style leaves to the package, each with the reason. The bridge merges the Dark or the Light file of the package under the style.
    private static readonly Dictionary<string, string> s_leftToThePackage = new()
    {
        [nameof(ColorPickerResourceKeys.ColorSquareThumbOuterBorderBrush)] = "The ring of the thumb sits on the colour of the square: a black ring reads on every colour of every palette.",
        [nameof(ColorPickerResourceKeys.ColorSquareThumbInnerBorderBrush)] = "The ring of the thumb sits on the colour of the square: a white ring inside the black one reads on every colour of every palette.",
        [nameof(ColorPickerResourceKeys.ColorSliderThumbBackground)] = "The thumb of a slider sits on the gradient of its channel, not on a surface of the palette.",
        [nameof(ColorPickerResourceKeys.ColorSliderThumbBorderBrush)] = "The dark outline of the thumb reads on the gradient of its channel on every palette.",
        [nameof(ColorPickerResourceKeys.ColorPickerCheckerboardBrush)] = "The checkerboard shows the transparency behind a colour with alpha, which the picker of the editors has not; the package has a dark and a light grey.",
        [nameof(ColorPickerResourceKeys.ColorPickerCheckerboardAlternateBrush)] = "The second grey of the checkerboard, as above.",
        [nameof(ColorPickerResourceKeys.ColorPickerCheckerboardSize)] = "The size of a cell of the checkerboard is a number, which no palette changes (the default template of the package sets it)."
    };

    // A sample of the mapped keys with the token that each one reads.
    private static readonly (ComponentResourceKey Key, string Token)[] s_samples =
    [
        (ColorPickerResourceKeys.ColorPickerBackground, "Color_Surface"),
        (ColorPickerResourceKeys.ColorPickerCaptionForeground, "Color_Text_Muted"),
        (ColorPickerResourceKeys.ColorPickerFieldBackground, "Color_Input_Background"),
        (ColorPickerResourceKeys.ColorPickerFieldBorderBrushError, "Color_Text_Error"),
        (ColorPickerResourceKeys.ColorSwatchGridSwatchBorderBrushSelected, "Color_Focus"),
        (ColorPickerResourceKeys.ColorSquareBorderBrush, "Color_Input_Border")
    ];

    private static IEnumerable<PropertyInfo> KeyProperties
        => typeof(ColorPickerResourceKeys).GetProperties(BindingFlags.Public | BindingFlags.Static).Where(static property => property.PropertyType == typeof(ComponentResourceKey));

    [TestMethod]
    public void EveryKeyIsMappedOrLeftToThePackageOnPurpose_AndNeverBoth()
    {
        StaUiThread.Run(() =>
        {
            var style = new ResourceDictionary { Source = DialogsThemeBridge.ColorPickerDictionaryUri };
            var unaccounted = new List<string>();
            var both = new List<string>();
            int keys = 0;

            foreach (PropertyInfo property in KeyProperties)
            {
                keys++;

                bool isMapped = style.Contains(property.GetValue(null)!);
                bool isLeftOut = s_leftToThePackage.ContainsKey(property.Name);

                if (!isMapped && !isLeftOut)
                    unaccounted.Add(property.Name);

                if (isMapped && isLeftOut)
                    both.Add(property.Name);
            }

            Assert.AreEqual(0, unaccounted.Count, "Keys that the style neither maps nor leaves to the package on purpose (a new key of the package?): " + string.Join(", ", unaccounted));
            Assert.AreEqual(0, both.Count, "Keys that are mapped and also listed as left out: " + string.Join(", ", both));
            Assert.AreEqual(31, keys, "The package has a different number of colour keys than the 31 that this slice counted; review the new ones.");
        });
    }

    [TestMethod]
    public void EveryKeyThatIsLeftOut_StillNamesAKeyOfThePackage()
    {
        string[] names = [.. KeyProperties.Select(static property => property.Name)];

        foreach (string name in s_leftToThePackage.Keys)
            CollectionAssert.Contains(names, name, "A key that the package no longer has is a stale exemption.");
    }

    [TestMethod]
    public void TheMappedKeys_FollowASwitchOfThePalette_AndTheLeftOutOnesTakeTheVariantOfThePackage()
    {
        StaUiThread.Run(() =>
        {
            using var themes = ThemingTestHost.Create();

            try
            {
                foreach (BuiltInTheme theme in BuiltInThemes.All)
                {
                    themes.Preview(theme.Id);

                    ThemeDefinition applied = ThemeManager.Current;
                    var variant = new ResourceDictionary { Source = applied.IsDark ? ColorPickerResourceKeys.DarkThemeUri : ColorPickerResourceKeys.LightThemeUri };

                    foreach ((ComponentResourceKey key, string token) in s_samples)
                        Assert.AreEqual(applied.Colors[token], ColorOf(key), $"{theme.Name}: {key.ResourceId} reads {token}");

                    foreach (PropertyInfo property in KeyProperties.Where(static property => s_leftToThePackage.ContainsKey(property.Name)))
                    {
                        object key = property.GetValue(null)!;

                        if (variant[key] is not SolidColorBrush expected)
                            continue;

                        Assert.AreEqual(expected.Color, ColorOf(key), $"{theme.Name}: {property.Name} comes from the {(applied.IsDark ? "Dark" : "Light")} file of the package");
                    }
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    private static Color ColorOf(object key)
        => ((SolidColorBrush)Application.Current.FindResource(key)).Color;
}
