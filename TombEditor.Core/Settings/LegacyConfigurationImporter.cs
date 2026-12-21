using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Settings;

namespace TombEditor.Settings;

/// <summary>
/// What the import of the old configuration did.
/// </summary>
/// <param name="AlreadyDone">Whether an earlier start did the import, so nothing was read.</param>
/// <param name="FileFound">Whether there was an old configuration file to read.</param>
/// <param name="Imported">How many settings were written: the values of the old file that differ from the defaults and that the settings did not hold yet.</param>
/// <param name="Problems">The values of the old file that could not be read (their defaults apply), and why the import did not finish when it did not.</param>
/// <param name="Done">Whether the import is recorded as done; when it is not, the next start tries again.</param>
public sealed record LegacyImportResult(bool AlreadyDone, bool FileFound, int Imported, IReadOnlyList<string> Problems, bool Done);

/// <summary>
/// Imports the old configuration of Tomb Editor (<c>TombEditorConfiguration.xml</c>) into the settings, once.
/// </summary>
/// <remarks>
/// <para>
/// The old file is read (<see cref="LegacyConfigurationReader"/>) and left as it is, so an earlier version of the editor still finds it. A value is written only
/// when it differs from the default and the settings hold no value of their own yet, so the files hold what the user changed and nothing that the new settings
/// have is overwritten.
/// </para>
/// <para>
/// The import is recorded in <see cref="TombEditorSettingsFiles.ImportMarkerFile"/> when it ends, also when there was no old file or the file was not XML, because
/// reading it again would give the same. When the settings cannot be written, nothing is recorded and the next start tries again.
/// </para>
/// </remarks>
public static class LegacyConfigurationImporter
{
    /// <summary>
    /// Imports the old configuration, unless an earlier start did.
    /// </summary>
    /// <param name="settings">The settings, loaded; a write that returns has reached the files.</param>
    /// <param name="files">The files of the settings.</param>
    /// <param name="resolveTheme">Turns the theme elements of the old file into the id of a theme, or <see langword="null"/> to take <c>UI_ColorTheme</c> as it is.</param>
    /// <param name="recentFiles">The recent level files that earlier versions kept in the application settings, outside the old file, or <see langword="null"/> for none.</param>
    /// <param name="cancellationToken">A token that cancels the import before the settings are written.</param>
    /// <returns>What was imported.</returns>
    /// <exception cref="IOException">The old file or the record cannot be read or written now; the import is tried again on the next start.</exception>
    /// <exception cref="UnauthorizedAccessException">Access to the old file or the record is denied now.</exception>
    public static async Task<LegacyImportResult> ImportAsync(
        ISettings settings,
        TombEditorSettingsFiles files,
        LegacyThemeResolver? resolveTheme = null,
        IReadOnlyList<string>? recentFiles = null,
        CancellationToken cancellationToken = default)
    {
        if (File.Exists(files.ImportMarkerFile))
            return new LegacyImportResult(AlreadyDone: true, FileFound: false, 0, [], Done: true);

        bool fileFound = File.Exists(files.LegacyConfigurationFile);
        LegacyConfigurationContent? content = fileFound ? LegacyConfigurationReader.ReadFile(files.LegacyConfigurationFile, resolveTheme) : null;
        IEnumerable<SettingValue> values = content?.Values ?? [];

        if (recentFiles is { Count: > 0 })
            values = values.Append(new SettingValue(UiStateSettings.RecentLevelFiles, recentFiles));

        SettingValue[] changes = [.. values.Where(value => !SettingValueComparer.AreEqual(value.Value, value.Descriptor.DefaultValue) && !settings.IsSet(value.Descriptor, SettingScopes.User))];
        IReadOnlyList<string> problems = content?.Problems ?? (fileFound ? [files.LegacyConfigurationFile + " is not a valid configuration file; the defaults apply."] : []);

        if (changes.Length > 0)
        {
            SettingsWriteResult result = await settings.SetValuesAsync(changes, SettingScopes.User, cancellationToken).ConfigureAwait(false);

            if (!result.Succeeded)
                return new LegacyImportResult(AlreadyDone: false, fileFound, 0, [.. problems, "The settings could not be written (" + result.Outcome + "): " + result.Reason], Done: false);
        }

        string record = (fileFound, content) switch
        {
            (false, _) => "There was no configuration of an earlier version to import.",
            (true, null) => "The configuration of an earlier version is not valid XML and was not imported.",
            _ => "The configuration of an earlier version was imported: " + changes.Length.ToString(CultureInfo.InvariantCulture) + " settings."
        };

        await MarkDoneAsync(files, record, cancellationToken).ConfigureAwait(false);

        return new LegacyImportResult(AlreadyDone: false, fileFound, changes.Length, problems, Done: true);
    }

    private static async Task MarkDoneAsync(TombEditorSettingsFiles files, string text, CancellationToken cancellationToken)
    {
        if (Path.GetDirectoryName(files.ImportMarkerFile) is { Length: > 0 } folder)
            Directory.CreateDirectory(folder);

        await File.WriteAllTextAsync(files.ImportMarkerFile, text + " " + DateTime.UtcNow.ToString("u", CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);
    }
}
