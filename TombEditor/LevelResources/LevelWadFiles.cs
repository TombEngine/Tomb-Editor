#nullable enable

using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Documents;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.Settings;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Threading;

namespace TombEditor.LevelResources;

/// <summary>The wads that a level takes in and gives up, each change one undo step, and the game version that follows the wads.</summary>
/// <remarks>The methods that take a window owner ask the user (a file dialog, a confirmation, a retry); the others ask nothing.</remarks>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="programSettings">The settings of the program, which say which engine a TR4 wad is for.</param>
/// <param name="notifications">Shows messages to the user.</param>
public sealed class LevelWadFiles(
    LevelSession session,
    ILevelDocument document,
    EditorUndoManager history,
    ISettings programSettings,
    INotificationService notifications)
{
    private LevelSettings Settings
        => session.Level.Settings;

    /// <summary>
    /// Loads wads, each with the sound catalog beside it. A wad that cannot be read asks the user to retry, to skip it (with several files) or to cancel, which adds none of them.
    /// </summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="chosenPaths">The files, or <see langword="null"/> to ask the user for them.</param>
    /// <returns>The wads that were added.</returns>
    public IReadOnlyList<ReferencedWad> Add(IWindowOwner owner, IEnumerable<string>? chosenPaths = null)
    {
        if (!history.EnsureNoResourceChangePending())
            return [];

        string[] paths = [.. chosenPaths ?? LevelFileDialog.BrowseFiles(owner, Settings, PathC.GetDirectoryNameTry(Settings.LevelFilePath),
            "Load object files (*.wad)", Wad2.FileExtensions, VariableType.LevelDirectory)];

        if (paths.Length == 0)
            return [];

        var wads = new ReferencedWad?[paths.Length];
        var catalogs = new ReferencedSoundCatalog?[paths.Length];
        var dialogs = new GraphicalDialogHandler(owner);

        // The window goes on meanwhile, and a copy of the level that is written then gives the level other paths for a moment.
        LevelSettings settings = Settings.Clone();

        ForEachInBackground(paths.Length, i => wads[i] = new ReferencedWad(settings, paths[i], dialogs));

        for (int i = 0; i < wads.Length; i++)
        {
            while (wads[i]?.LoadException is { } exception)
            {
                switch (AskAboutUnreadable(owner, paths[i], exception, paths.Length == 1))
                {
                    case MessageBoxOutcome.Retry:
                        wads[i]?.Reload(settings);
                        break;

                    case MessageBoxOutcome.Ignore:
                        wads[i] = null;
                        break;

                    default:
                        return [];
                }
            }
        }

        ForEachInBackground(paths.Length, i =>
        {
            if (ReferencedWadLoader.FindCompanionCatalog(settings, paths[i]) is { } catalog)
                catalogs[i] = new ReferencedSoundCatalog(settings, catalog, dialogs);
        });

        List<ReferencedWad> added = [.. wads.OfType<ReferencedWad>()];

        List<ReferencedSoundCatalog> addedCatalogs = [.. catalogs.OfType<ReferencedSoundCatalog>()];

        // The user can save the level into another folder meanwhile.
        LevelFileMove.KeepFiles(settings, Settings, added, addedCatalogs);

        return AddLoaded(added, addedCatalogs) ? added : [];
    }

    /// <summary>Puts loaded wads and their sound catalogs before those of the level, and changes the game version to the one of the wads when they ask for it (<see cref="MatchGameVersion"/>).</summary>
    /// <param name="wads">The wads; without any, nothing is added.</param>
    /// <param name="soundCatalogs">The sound catalogs. Those that the level has already are left out.</param>
    /// <returns><see langword="false"/> when nothing was added.</returns>
    public bool AddLoaded(List<ReferencedWad> wads, List<ReferencedSoundCatalog> soundCatalogs)
    {
        if (wads.Count == 0 || !history.EnsureNoResourceChangePending())
            return false;

        if (FindDamage(wads) is { } damage)
            notifications.NotifyOrClear(damage, PopupType.Warning);

        // A catalog that the level has already keeps its place.
        var known = Settings.SoundCatalogs.Select(GetFile).ToHashSet(StringComparer.OrdinalIgnoreCase);

        soundCatalogs = soundCatalogs.FindAll(catalog => string.IsNullOrEmpty(catalog.Path) || known.Add(GetFile(catalog)));

        string? GetFile(ReferencedSoundCatalog catalog)
            => Settings.MakeAbsolute(catalog.Path);

        void Insert(LevelSettings settings)
        {
            settings.Wads.InsertRange(0, wads);
            settings.SoundCatalogs.InsertRange(0, soundCatalogs);
        }

        using ResourceChangeScope undo = history.BeginResourceChange(Insert);

        Insert(Settings);
        document.AnnounceLoadedWadsChange();

        if (MatchGameVersion(Settings))
        {
            document.AnnounceGameVersionChange();
            notifications.NotifyOrClear(DescribeNewVersion(Settings), PopupType.Info);
        }

        return true;
    }

    /// <summary>
    /// Changes the game version of settings, and the extension of the level that they build, to the one version that all wads have. Wads of different versions change nothing, and the user is told.
    /// </summary>
    /// <param name="settings">The settings, of the level or a copy of them.</param>
    /// <param name="addedWads">Wads that count beside those of the settings; one that is not loaded is <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the game version was changed.</returns>
    public bool MatchGameVersion(LevelSettings settings, IEnumerable<Wad2?>? addedWads = null)
    {
        TRVersion.Game before = settings.GameVersion;

        if (MatchGameVersionQuietly(settings, addedWads) is { } problem)
            notifications.NotifyOrClear(problem, PopupType.Warning);

        return settings.GameVersion != before;
    }

    /// <summary>Does the same as <see cref="MatchGameVersion"/> and tells the user nothing.</summary>
    /// <param name="settings">The settings, of the level or a copy of them.</param>
    /// <param name="addedWads">Wads that count beside those of the settings; one that is not loaded is <see langword="null"/>.</param>
    /// <returns>What the user should know when the wads have different versions, or <see langword="null"/>.</returns>
    public string? MatchGameVersionQuietly(LevelSettings settings, IEnumerable<Wad2?>? addedWads = null)
    {
        Wad2[] wads = [.. (addedWads ?? []).Concat(settings.Wads.Select(static wad => wad.Wad)).OfType<Wad2>()];

        if (wads.Length == 0)
            return null;

        TRVersion.Game version = wads[0].GameVersion.Native();

        if (wads.Any(wad => wad.GameVersion.Native() != version))
            return "Loaded wads have different game version.\nRemove wrong wads or use WadTool to fix the problem.";

        // A level of an engine that nobody knows could not be opened again.
        if (version == settings.GameVersion.Native() || !Enum.IsDefined(version))
            return null;

        // A wad of TR4 cannot be told from one of an NG engine, so the engine of new levels decides when it is one of those.
        if (version == TRVersion.Game.TR4 && programSettings.Get(GeneralSettings.DefaultGameVersion) is var preferred && preferred.IsNG())
            version = preferred;

        settings.GameVersion = version;
        settings.ConvertLevelExtension();
        return null;
    }

    /// <summary>Tells what the user should know of wads that were read with a loss.</summary>
    /// <param name="wads">The wads.</param>
    /// <returns>The message, or <see langword="null"/>.</returns>
    public static string? FindDamage(IEnumerable<ReferencedWad> wads)
    {
        if (wads.Any(static wad => wad.Wad?.HasUnknownData ?? false))
            return "Loaded wad2 is of newer version than your editor.\nSome data was lost. Please use newer version of Tomb Editor.";

        return wads.Any(static wad => wad.Wad?.HasDamagedData ?? false) ? "Parts of a loaded wad2 are damaged and could not be read." : null;
    }

    /// <summary>Gets the message that the wads gave the level another game version.</summary>
    /// <param name="settings">The settings, with the new version.</param>
    /// <returns>The message.</returns>
    public static string DescribeNewVersion(LevelSettings settings)
        => "Game version was changed to " + settings.GameVersion + " to match loaded wads version.";

    /// <summary>Removes every wad from the level once the user has agreed (<see cref="RemoveAll()"/>).</summary>
    /// <param name="owner">The window that owns the question.</param>
    /// <returns><see langword="false"/> when it did nothing.</returns>
    public bool RemoveAll(IWindowOwner owner)
    {
        return UserDialogs.Show(owner, "Are you sure to delete ALL " + Settings.Wads.Count + " wad files loaded?", "Are you sure?", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes && RemoveAll();
    }

    /// <summary>Removes every wad from the level. The sound catalogs stay.</summary>
    /// <returns><see langword="false"/> when it did nothing.</returns>
    public bool RemoveAll()
    {
        if (!history.EnsureNoResourceChangePending())
            return false;

        LevelSettings settings = Settings.Clone();

        settings.Wads.Clear();
        history.UpdateLevelSettingsWithUndo(settings);

        return true;
    }

    private static MessageBoxOutcome AskAboutUnreadable(IWindowOwner owner, string path, Exception exception, bool isOnly)
        => UserDialogs.Show(owner, $"An error occurred while loading object file '{path}'.\nError message: {exception.GetType()}", "Unable to load object file.",
            isOnly ? MessageBoxButtons.RetryCancel : MessageBoxButtons.AbortRetryIgnore, MessageBoxIcon.Error, isOnly ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1);

    // The loaders ask the user on the thread of the window, so that thread goes on with its messages while it waits for them.
    private static void ForEachInBackground(int count, Action<int> load)
    {
        using Task loading = Task.Run(() => Parallel.For(0, count, load));

        while (!loading.IsCompleted)
        {
            Thread.Sleep(1);
            DispatcherEvents.ProcessPending();
        }
    }
}
