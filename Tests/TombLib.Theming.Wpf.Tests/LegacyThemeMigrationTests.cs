using System.Globalization;
using TombLib.Theming.Wpf;

namespace TombLib.Theming.Wpf.Tests;

/// <summary>
/// The UI brightness of older versions becomes the Black theme once (F43, decision 34): at 75 percent or less on Dark, or with no theme chosen.
/// </summary>
[TestClass]
public class LegacyThemeMigrationTests
{
    [TestMethod]
    [DataRow(null, "50")]
    [DataRow("", "50")]
    [DataRow("darkui.dark", "50")]
    [DataRow("darkui.dark", "75")]
    [DataRow("DarkUI.Dark", "60")]
    [DataRow(null, "72.5")]
    [DataRow(null, "0")]
    public void ADimmedDark_BecomesBlack(string? storedId, string brightness)
        => Assert.AreEqual("darkui.black", LegacyThemeMigration.FromDarkBrightness(storedId, brightness));

    [TestMethod]
    [DataRow(null, "76")]
    [DataRow(null, "100")]
    [DataRow("darkui.dark", "90")]
    [DataRow("darkui.dark", "75.5")]
    [DataRow(null, "dim")]
    [DataRow(null, "72,5")]
    [DataRow(null, null)]
    [DataRow("darkui.dark", "")]
    [DataRow("darkui.light", "50")]
    [DataRow("darkui.classic", "50")]
    [DataRow("user.midnight", "50")]
    public void AnythingElse_KeepsTheStoredId(string? storedId, string? brightness)
        => Assert.AreEqual(storedId, LegacyThemeMigration.FromDarkBrightness(storedId, brightness));

    [TestMethod]
    public void TheBrightness_IsReadInTheInvariantCulture_WhateverTheCultureOfTheThread()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;

        try
        {
            // A comma culture would read "72.5" as 725.
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

            Assert.AreEqual("darkui.black", LegacyThemeMigration.FromDarkBrightness(null, "72.5"));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
