using System.Numerics;
using TombEditor.Settings;
using TombEditor.Tests.Settings.Infrastructure;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Settings;

[TestClass]
public sealed class TombEditorSettingsCatalogTests
{
    [TestMethod]
    public void EveryIdIsUnique_AndTheRegistryTakesTheCatalog()
    {
        string[] duplicates = [.. TombEditorSettingsCatalog.All.GroupBy(static descriptor => descriptor.Id).Where(static group => group.Count() > 1).Select(static group => group.Key)];

        Assert.AreEqual(0, duplicates.Length, string.Join(", ", duplicates));

        var registry = new SettingsRegistry();
        registry.Register(TombEditorSettingsCatalog.All);

        Assert.AreEqual(TombEditorSettingsCatalog.All.Count, registry.Descriptors.Count);
    }

    [TestMethod]
    public void TheUiState_IsOnTheHiddenStatePage_AndNothingElseIs()
    {
        foreach (SettingDescriptor descriptor in TombEditorSettingsCatalog.All)
        {
            bool isState = TombEditorSettingsCatalog.UiState.Contains(descriptor);

            Assert.AreEqual(isState, descriptor.Id.StartsWith(UiStateSettings.IdPrefix, StringComparison.Ordinal), descriptor.Id);
            Assert.AreEqual(isState, descriptor.Category.Split('/')[0] == UiStateSettings.PageId, descriptor.Id + " " + descriptor.Category);
        }
    }

    [TestMethod]
    public void EveryDefault_PassesItsOwnValidation()
    {
        foreach (SettingDescriptor descriptor in TombEditorSettingsCatalog.All)
            Assert.IsNull(descriptor.ValidateValue(descriptor.DefaultValue), descriptor.Id);
    }

    [TestMethod]
    public void EverySetting_HasATitleAndADescriptionWithAKeyOfItsOwn()
    {
        foreach (SettingDescriptor descriptor in TombEditorSettingsCatalog.All)
        {
            Assert.AreEqual("~TombEditor.Settings." + descriptor.Id + ".Title", descriptor.Title.Key, descriptor.Id);
            Assert.AreEqual("~TombEditor.Settings." + descriptor.Id + ".Description", descriptor.Description.Key, descriptor.Id);
            Assert.IsFalse(string.IsNullOrWhiteSpace(descriptor.Title.English), descriptor.Id);
            Assert.IsFalse(string.IsNullOrWhiteSpace(descriptor.Description.English), descriptor.Id);
        }
    }

    [TestMethod]
    public void TheDefaults_AreTheDefaultsOfTheConfiguration()
    {
        var forwarder = new ConfigurationForwarder(typeof(LegacyConfigurationShape));

        foreach ((SettingDescriptor descriptor, object? value) in forwarder.Capture(new LegacyConfigurationShape()))
            Assert.IsTrue(SettingValueComparer.AreEqual(descriptor.DefaultValue, value), descriptor.Id + ": the configuration starts with " + Describe(value) + ", the setting with " + Describe(descriptor.DefaultValue) + ".");
    }

    [TestMethod]
    public void TheForwarderFindsEveryProperty_AndCoversEverySettingButTheRecentFiles()
    {
        var forwarder = new ConfigurationForwarder(typeof(LegacyConfigurationShape));

        Assert.AreEqual(0, forwarder.MissingProperties.Count, string.Join(", ", forwarder.MissingProperties));

        SettingDescriptor[] notForwarded = [.. TombEditorSettingsCatalog.All.Except(forwarder.Descriptors)];

        CollectionAssert.AreEqual(new SettingDescriptor[] { UiStateSettings.RecentLevelFiles }, notForwarded, "The recent files are kept by the application settings and copied on each save.");
    }

    [TestMethod]
    public void TheColorText_KeepsEveryColorOfTheByteGrid()
    {
        for (int channel = 0; channel < 256; channel += 5)
        {
            var color = new Vector4(channel / 255.0f, (255 - channel) / 255.0f, (channel * 7 % 256) / 255.0f, (channel * 3 % 256) / 255.0f);

            Assert.IsTrue(ColorText.TryParse(ColorText.Format(color), out Vector4 parsed), ColorText.Format(color));
            Assert.AreEqual(color, parsed, ColorText.Format(color));
        }

        Assert.AreEqual("#FF8000", ColorText.Format(new Vector4(1.0f, 128 / 255.0f, 0.0f, 1.0f)), "An opaque color has no alpha digits.");
        Assert.IsFalse(ColorText.TryParse("#12345", out _));
        Assert.IsFalse(ColorText.TryParse("red", out _));
    }

    private static string Describe(object? value)
        => value is null ? "null" : System.Text.Json.JsonSerializer.Serialize(value);
}
