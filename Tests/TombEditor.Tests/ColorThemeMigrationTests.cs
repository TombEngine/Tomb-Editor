#nullable enable

using System.IO;
using System.Text;

namespace TombEditor.Tests;

/// <summary>
/// The configuration of earlier versions stores the theme as the name of the DarkUI palette in <c>UI_WpfTheme</c>. It is read once, mapped to the id of
/// the same built-in theme in <c>UI_ColorTheme</c>, and the element is dropped by the next save (R9 plan, section 4).
/// </summary>
[TestClass]
public class ColorThemeMigrationTests
{
    [DataTestMethod]
    [DataRow("Dark", "darkui.dark")]
    [DataRow("Black", "darkui.black")]
    [DataRow("Light", "darkui.light")]
    [DataRow("WinRoomEdit", "darkui.classic")]
    [DataRow("light", "darkui.light")]
    public void TheLegacyPaletteNameBecomesTheIdOfTheSameBuiltInTheme(string legacy, string expectedId)
    {
        var configuration = Load($"<UI_WpfTheme>{legacy}</UI_WpfTheme>");

        Assert.AreEqual(legacy, configuration.UI_WpfTheme, "The old element is read as text.");

        configuration.MigrateLegacyColorTheme();

        Assert.AreEqual(expectedId, configuration.UI_ColorTheme);
        Assert.IsNull(configuration.UI_WpfTheme);
    }

    [DataTestMethod]
    [DataRow("<UI_WpfTheme>Neon</UI_WpfTheme>")]
    [DataRow("<UI_WpfTheme>3</UI_WpfTheme>")]
    [DataRow("<UI_WpfTheme></UI_WpfTheme>")]
    [DataRow("")]
    public void AnUnknownOrMissingLegacyValueLeavesTheChoiceEmpty(string element)
    {
        var configuration = Load(element);

        configuration.MigrateLegacyColorTheme();

        Assert.IsNull(configuration.UI_ColorTheme, "No id means the default, Dark.");
        Assert.IsNull(configuration.UI_WpfTheme);
    }

    [TestMethod]
    public void AChosenThemeIsKeptAndTheLegacyElementIsStillCleared()
    {
        var configuration = Load("<UI_ColorTheme>vscode.monokai</UI_ColorTheme><UI_WpfTheme>Light</UI_WpfTheme>");

        configuration.MigrateLegacyColorTheme();

        Assert.AreEqual("vscode.monokai", configuration.UI_ColorTheme);
        Assert.IsNull(configuration.UI_WpfTheme);
    }

    [TestMethod]
    public void SavingTheMigratedConfigurationDropsTheLegacyElementAndWritesTheId()
    {
        var configuration = Load("<UI_WpfTheme>Black</UI_WpfTheme>");

        configuration.MigrateLegacyColorTheme();

        string saved = Save(configuration);

        Assert.IsFalse(saved.Contains("UI_WpfTheme", StringComparison.Ordinal), "The legacy element must not be written back.");
        StringAssert.Contains(saved, "<UI_ColorTheme>darkui.black</UI_ColorTheme>");

        // A second start reads the new element and has nothing left to migrate.
        var reloaded = Load(saved);

        reloaded.MigrateLegacyColorTheme();

        Assert.AreEqual("darkui.black", reloaded.UI_ColorTheme);
    }

    [TestMethod]
    public void ADefaultConfigurationWritesNeitherElement()
    {
        string saved = Save(new Configuration());

        Assert.IsFalse(saved.Contains("UI_WpfTheme", StringComparison.Ordinal));
        Assert.IsFalse(saved.Contains("UI_ColorTheme", StringComparison.Ordinal), "No choice was made, so the default (Dark) is not stored.");
    }

    // The configuration with one more element: the other elements keep their defaults.
    private static Configuration Load(string element)
    {
        string xml = element.StartsWith("<?xml", StringComparison.Ordinal)
            ? element
            : $"<?xml version=\"1.0\" encoding=\"utf-8\"?><Configuration>{element}</Configuration>";

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));

        return new Configuration().Load<Configuration>(stream);
    }

    private static string Save(Configuration configuration)
    {
        using var stream = new MemoryStream();

        configuration.Save(stream);

        return Encoding.UTF8.GetString(stream.ToArray()).TrimStart('﻿');
    }
}
