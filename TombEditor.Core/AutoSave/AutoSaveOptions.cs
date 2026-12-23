using TombEditor.Settings;
using TombLib.Workbench.Settings;

namespace TombEditor.AutoSave;

/// <summary>
/// How the autosave names its backups and how many it keeps, as the settings give them.
/// </summary>
/// <param name="DateFirst">Whether the date comes before the name of the level in the name of a backup.</param>
/// <param name="Separator">The text between the name of the level and the date.</param>
/// <param name="DateFormat">The format of the date, a .NET date and time format of the current culture.</param>
/// <param name="Cleanup">Whether the oldest backups of the level are deleted beyond <paramref name="MaxCount"/>.</param>
/// <param name="MaxCount">How many backups of the level are kept when <paramref name="Cleanup"/> is on.</param>
public sealed record AutoSaveOptions(bool DateFirst, string Separator, string DateFormat, bool Cleanup, int MaxCount)
{
    /// <summary>Reads the options from the settings.</summary>
    /// <param name="settings">The settings.</param>
    /// <returns>The options.</returns>
    public static AutoSaveOptions Read(ISettings settings) => new(
        settings.Get(GeneralSettings.AutoSaveNamePutDateFirst),
        settings.Get(GeneralSettings.AutoSaveNameSeparator),
        settings.Get(GeneralSettings.AutoSaveDateTimeFormat),
        settings.Get(GeneralSettings.AutoSaveCleanupEnabled),
        settings.Get(GeneralSettings.AutoSaveCleanupMaxCount));
}
