#nullable enable

using NLog;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Threading;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor;

/// <summary>
/// Saves a backup of the level of the editor at the interval of the settings (<see cref="GeneralSettings.AutoSaveEnabled"/>,
/// <see cref="GeneralSettings.AutoSaveIntervalSeconds"/>) while it has unsaved changes, beside the level file (an untitled level in the user data of Tomb Editor),
/// and deletes the oldest backups beyond the count of the settings.
/// </summary>
internal sealed class LevelAutoSave : IDisposable
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly Editor _editor;
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Background);
    private volatile bool _saving;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelAutoSave"/> class.
    /// </summary>
    /// <param name="editor">The editor whose level is saved.</param>
    public LevelAutoSave(Editor editor)
    {
        _editor = editor;
        _timer.Tick += OnTick;
    }

    /// <summary>
    /// Applies the interval and the switch of the settings; the timer runs while the level has unsaved changes.
    /// </summary>
    public void ApplySettings()
    {
        int seconds = _editor.Settings.Get(GeneralSettings.AutoSaveIntervalSeconds);

        _timer.Interval = seconds > 0 ? TimeSpan.FromSeconds(seconds) : TimeSpan.FromMilliseconds(int.MaxValue);
        _timer.IsEnabled = _editor.Settings.Get(GeneralSettings.AutoSaveEnabled) && _editor.HasUnsavedChanges;
    }

    /// <summary>
    /// Starts the timer, when the settings ask for backups, after a change of the level.
    /// </summary>
    public void LevelChanged()
        => _timer.IsEnabled = _editor.Settings.Get(GeneralSettings.AutoSaveEnabled);

    /// <inheritdoc/>
    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= OnTick;
    }

    private void OnTick(object? sender, EventArgs e)
        => Save();

    private void Save()
    {
        // The values are read here, on the thread of the editor; the backup is written on a thread of its own.
        Level? level = _editor.Level;
        ISettings settings = _editor.Settings;

        if (!settings.Get(GeneralSettings.AutoSaveEnabled) || !_editor.HasUnsavedChanges || level is null)
            return;

        bool dateFirst = settings.Get(GeneralSettings.AutoSaveNamePutDateFirst);
        string separator = settings.Get(GeneralSettings.AutoSaveNameSeparator);
        string dateFormat = settings.Get(GeneralSettings.AutoSaveDateTimeFormat);
        bool cleanup = settings.Get(GeneralSettings.AutoSaveCleanupEnabled);
        int maxCount = settings.Get(GeneralSettings.AutoSaveCleanupMaxCount);

        // Writing the level while the editor changes it may produce a broken backup; the level file itself is never touched.
        var thread = new Thread(() =>
        {
            if (_saving)
                return;

            try
            {
                _saving = true;

                string path;
                string fileNameBase;

                if (string.IsNullOrEmpty(level.Settings.LevelFilePath))
                {
                    // An untitled level has no folder of its own: its backups go to the user data of Tomb Editor, never to the install folder.
                    path = Path.Combine(SuiteUserData.GetToolFolder(SuiteUserData.TombEditor), "Autosave");
                    Directory.CreateDirectory(path);
                    fileNameBase = "Untitled";
                }
                else
                {
                    path = Path.GetDirectoryName(level.Settings.LevelFilePath) ?? string.Empty;
                    fileNameBase = Path.GetFileNameWithoutExtension(level.Settings.LevelFilePath);
                }

                DateTime now = DateTime.Now;
                string date = now.ToString(dateFormat, CultureInfo.CurrentCulture);
                string fileName = Path.Combine(path, (dateFirst ? date + separator + fileNameBase : fileNameBase + separator + date) + ".backup.prj2");

                Prj2Writer.SaveToPrj2(fileName, level);

                if (cleanup)
                {
                    var ordered = new DirectoryInfo(path)
                        .EnumerateFiles(dateFirst ? "*" + separator + fileNameBase + ".backup.prj2" : fileNameBase + separator + "*.backup.prj2")
                        .OrderBy(file => file.Name)
                        .Select(file => file.Name)
                        .ToList();

                    for (int i = 0; i < ordered.Count - maxCount; i++)
                        File.Delete(Path.Combine(path, ordered[i]));
                }

                _editor.AutoSaveCompleted(null, fileName, now);
            }
            catch (Exception exception)
            {
                s_logger.Error(exception, "Auto save failed!");
                _editor.AutoSaveCompleted(exception, "", DateTime.Now);
            }
            finally
            {
                _saving = false;
            }
        });

        thread.Start();
    }
}
