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
        var reader = new ConfigurationShapeReader(typeof(LegacyConfigurationShape));

        foreach ((SettingDescriptor descriptor, object? value) in reader.Capture(new LegacyConfigurationShape()))
            Assert.IsTrue(SettingValueComparer.AreEqual(descriptor.DefaultValue, value), descriptor.Id + ": the configuration starts with " + Describe(value) + ", the setting with " + Describe(descriptor.DefaultValue) + ".");
    }

    [TestMethod]
    public void TheReaderFindsEveryProperty_AndCoversEverySettingButTheOnesItNeverHeld()
    {
        var reader = new ConfigurationShapeReader(typeof(LegacyConfigurationShape));

        Assert.AreEqual(0, reader.MissingProperties.Count, string.Join(", ", reader.MissingProperties));

        SettingDescriptor[] notRead = [.. TombEditorSettingsCatalog.All.Except(reader.Descriptors)];

        CollectionAssert.AreEqual(new SettingDescriptor[] { ViewportSettings.ShowRoomLightsOnObjects, ViewportSettings.ShowFogBulbs, ViewportSettings.ShowDistanceFog, ViewportSettings.ShowParticleEffects, ViewportSettings.ShowFlyModeCrosshair, ViewportSettings.ShowEnemyReach, ViewportSettings.AnimateTexturesAndEffects, ViewportSettings.ShowTriggerLinks, ViewportSettings.ShowDirectionMarks, GizmoSettings.ArrowsFollowObject, GizmoSettings.HasFixedSize, ThemeSettings.Map2D, UiStateSettings.ToolbarButtons, UiStateSettings.GridPaintCountsWallPieces, UiStateSettings.RecentLevelFiles, ExtensionSettings.TurnedOn, ExtensionSettings.HiddenStatusItems, ExtensionSettings.Options, ExtensionSettings.Windows }, notRead, "The room lights on objects, the fog, the particle effects, the crosshair of the fly mode, the reach of an enemy, the animated textures, the direction marks, the arrows of the gizmo along the object and its fixed size, the look of the 2D map, the option of the grid paint tool and the extensions are newer than the configuration file, the toolbar starts with its new buttons, and the recent files were kept outside of it.");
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
