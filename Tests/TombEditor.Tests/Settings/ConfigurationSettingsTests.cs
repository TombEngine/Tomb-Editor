#nullable enable

using System.IO;
using System.Text;
using System.Xml.Linq;
using TombEditor.Settings;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Settings;

/// <summary>
/// The settings against the configuration class of the editor itself: the forwarder finds every property, the defaults agree, and the theme of the old file is
/// imported by the rules that the configuration used.
/// </summary>
[TestClass]
public class ConfigurationSettingsTests
{
    [TestMethod]
    public void TheForwarder_FindsEveryPropertyOfTheConfiguration()
    {
        var forwarder = new ConfigurationForwarder(typeof(Configuration));

        Assert.AreEqual(0, forwarder.MissingProperties.Count, string.Join(", ", forwarder.MissingProperties));
    }

    [TestMethod]
    public void TheDefaultsOfTheSettings_AreTheDefaultsOfTheConfiguration()
    {
        var forwarder = new ConfigurationForwarder(typeof(Configuration));

        foreach ((SettingDescriptor descriptor, object? value) in forwarder.Capture(new Configuration()))
            Assert.IsTrue(SettingValueComparer.AreEqual(descriptor.DefaultValue, value), descriptor.Id);
    }

    [DataTestMethod]
    [DataRow("<UI_WpfTheme>Black</UI_WpfTheme>")]
    [DataRow("<UI_WpfTheme>WinRoomEdit</UI_WpfTheme>")]
    [DataRow("<UI_WpfTheme>Neon</UI_WpfTheme>")]
    [DataRow("<UI_FormColor_Brightness>60</UI_FormColor_Brightness>")]
    [DataRow("<UI_FormColor_Brightness>90</UI_FormColor_Brightness>")]
    [DataRow("<UI_ColorTheme>darkui.dark</UI_ColorTheme><UI_FormColor_Brightness>50</UI_FormColor_Brightness>")]
    [DataRow("<UI_ColorTheme>vscode.monokai</UI_ColorTheme><UI_WpfTheme>Light</UI_WpfTheme><UI_FormColor_Brightness>50</UI_FormColor_Brightness>")]
    [DataRow("<UI_WpfTheme>Light</UI_WpfTheme><UI_FormColor_Brightness>50</UI_FormColor_Brightness>")]
    [DataRow("")]
    public void TheImportedTheme_IsTheThemeThatTheConfigurationMigrated(string elements)
    {
        string xml = "<?xml version=\"1.0\" encoding=\"utf-8\"?><Configuration>" + elements + "</Configuration>";
        Configuration configuration;

        using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml)))
            configuration = new Configuration().Load<Configuration>(stream);

        configuration.MigrateLegacyColorTheme();
        configuration.MigrateLegacyBrightness();

        LegacyConfigurationContent content = LegacyConfigurationReader.Read(XDocument.Parse(xml), LegacyThemeChoice.Resolve) ?? throw new AssertFailedException("The file is read.");
        object? imported = content.Values.Where(static value => value.Descriptor == ThemeSettings.ColorTheme).Select(static value => value.Value).SingleOrDefault();

        Assert.AreEqual(configuration.UI_ColorTheme, imported);
    }
}
