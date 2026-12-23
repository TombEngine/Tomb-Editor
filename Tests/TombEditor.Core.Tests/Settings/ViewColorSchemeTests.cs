using System.Numerics;
using TombEditor.Settings;
using TombLib.Rendering;

namespace TombEditor.Tests.Settings;

[TestClass]
public sealed class ViewColorSchemeTests
{
    [TestMethod]
    public void TheSchemeHoldsTheColorsOfTheSettings_AndLeavesTheDefaultSchemeAlone()
    {
        using TombEditorSettingsHost host = TombEditorSettingsHost.CreateInMemory();
        Vector4 background = ColorScheme.Default.Color3DBackground;
        _ = host.Settings.SetAsync(ThemeSettings.Background3D, "#102030").Result;
        _ = host.Settings.SetAsync(ThemeSettings.Trigger, "not a color").Result;
        _ = host.Settings.SetAsync(UiStateSettings.ColorPickerCustomColors, ["#FF0000"]).Result;

        ColorScheme scheme = ViewColorScheme.Read(host.Settings);

        Assert.AreEqual(new Vector4(0x10 / 255.0f, 0x20 / 255.0f, 0x30 / 255.0f, 1.0f), scheme.Color3DBackground);
        Assert.AreEqual(ColorScheme.Default.ColorTrigger, scheme.ColorTrigger, "A text that is no color keeps the default.");
        Assert.AreEqual(new Vector4(1, 0, 0, 1), scheme.CustomColors[0]);
        Assert.AreEqual(background, ColorScheme.Default.Color3DBackground);
    }
}
