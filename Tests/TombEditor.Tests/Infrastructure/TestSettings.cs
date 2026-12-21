using TombEditor.Settings;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// Makes the settings of an editor under test: in memory, at their defaults, with every change in force and its notices raised when the write returns.
/// </summary>
internal static class TestSettings
{
    /// <summary>
    /// Makes settings at their defaults.
    /// </summary>
    /// <returns>The settings.</returns>
    public static ISettings Create()
        => TombEditorSettingsHost.CreateInMemory().Settings;

    /// <summary>
    /// Makes settings that start no background work in the editor: no statistics of the level, which a background task computes, no watcher of the level files and
    /// no autosave, each of which would race with the test.
    /// </summary>
    /// <returns>The settings.</returns>
    public static ISettings Quiet()
    {
        ISettings settings = Create();

        _ = settings.SetValuesAsync(
        [
            new SettingValue(UiStateSettings.CurrentLayout, LayoutState.Default with { ShowStats = false }),
            new SettingValue(GeneralSettings.ReloadFilesAutomaticallyWhenChanged, false),
            new SettingValue(GeneralSettings.AutoSaveEnabled, false)
        ]).Result;

        return settings;
    }

    /// <summary>
    /// Makes settings at their defaults but one.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="descriptor">The setting.</param>
    /// <param name="value">Its value.</param>
    /// <returns>The settings.</returns>
    public static ISettings With<T>(SettingDescriptor<T> descriptor, T value)
    {
        ISettings settings = Create();

        settings.SetAsync(descriptor, value).Wait();

        return settings;
    }
}
