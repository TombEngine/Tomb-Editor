#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using Nickelony.Toolkit.Undo;
using NLog;
using SoundTool.Commands;
using SoundTool.Services;
using SoundTool.Settings;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Xml.Serialization;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Services.Abstract;
using TombLib.Wad;
using TombLib.Workbench.Commands;

namespace SoundTool.ViewModels;

/// <summary>
/// Coordinates catalog editing, sample preview and persistence independently of the view.
/// </summary>
/// <remarks>
/// <para>
/// The public methods are the operations of the application. Menus, buttons and keys reach them only through the commands of
/// <see cref="SoundToolCommandContributor"/>, so every run goes through the command host; the program calls <see cref="Initialize"/> at startup and the window calls
/// <see cref="CanClose"/> when it closes, which are not commands.
/// </para>
/// <para>
/// An operation of a command of the kind Action throws when it fails and never opens a dialog or a message: the host reports the failure as the failed run, and the
/// window shows it to the user. Only the operations of Interactive commands ask the user and
/// show their own errors.
/// </para>
/// </remarks>
public partial class MainViewModel : ObservableObject
{
    private const string NoSound = "No sound is selected.";

    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private const string CatalogFilter = "Sound catalogs|*.xml;*.txt;*.sfx|XML sound catalogs|*.xml|Legacy sound catalogs|*.txt|Compiled TRLE sound files|*.sfx";
    private readonly ISoundToolSettingsStore _settings;
    private readonly ISoundToolDialogs _dialogs;
    private readonly IMessageService _messages;
    private readonly ISoundClipboard _clipboard;
    private readonly ISoundPlayer _player;
    private readonly UndoHistory _history;
    private readonly ILocalizationService _text;
    private string? _currentArchive;
    private Level? _referenceLevel;

    [ObservableProperty] private SoundInfoViewModel? _selectedSound;
    [ObservableProperty] private SampleViewModel? _selectedSample;
    [ObservableProperty] private string _searchText = string.Empty;

    public ObservableCollection<SoundInfoViewModel> Sounds { get; } = [];
    public ObservableCollection<string> RecentFiles { get; } = [];

    /// <summary>Gets the sounds that the search shows and the selected one of them, for the list.</summary>
    public FilteredSelection<SoundInfoViewModel> ShownSounds { get; }

    /// <summary>Gets or sets what lists the sounds in the order that the user sees them, or <see langword="null"/> for the order of the ids.</summary>
    public Func<IEnumerable<SoundInfoViewModel>>? GetShownSounds { get; set; }

    /// <summary>Gets or sets what takes over the number that is still being typed, before another sound is selected and before the catalog is saved or closed.</summary>
    public Action? CommitInput { get; set; }

    /// <summary>Gets or sets what does the same for something that comes while the user types: a text that is no number yet stays as it is.</summary>
    public Action? CommitFinishedInput { get; set; }

    /// <summary>Gets or sets the action that searches at once for a text that is still typed in the search box.</summary>
    public Action? ApplySearch { get; set; }

    public IReadOnlyList<SampleViewModel> SelectedSamples { get; set; } = [];
    public IReadOnlyList<LoopBehaviourOption> LoopBehaviours => LoopBehaviourOption.All;
    public bool HasSelection => SelectedSound is not null;
    public bool HasReferenceLevel => _referenceLevel is not null;

    /// <summary>Gets the reference project, whose folders have the samples, or <see langword="null"/> for none. Nothing changes it after it was read.</summary>
    public Level? ReferenceLevel => _referenceLevel;
    public bool IsDirty => _history.IsDirty;
    public bool CanSave => _currentArchive is null || IsDirty;
    public bool HasRecentFiles => RecentFiles.Count > 0;
    public string Title => "SoundTool - " + (_currentArchive ?? "Untitled") + (IsDirty ? "*" : string.Empty);

    /// <summary>Gets the full path of the open XML catalog, or <see langword="null"/> while the catalog has no file it saves to; <see cref="Title"/> reports a change.</summary>
    public string? CurrentArchive => _currentArchive;

    public string Status => "Sound Infos: " + Sounds.Count + (_referenceLevel is null ? string.Empty : " | Reference project: " + _settings.Current.ReferenceProject);

    public MainViewModel(ISoundToolSettingsStore settings, ISoundToolDialogs dialogs, IMessageService messages, ISoundClipboard clipboard, ISoundPlayer player, UndoHistory history, ILocalizationService text)
    {
        ShownSounds = new FilteredSelection<SoundInfoViewModel>(Sounds, IsFound, () => SelectedSound, sound => SelectedSound = sound);
        _settings = settings;
        _dialogs = dialogs;
        _messages = messages;
        _clipboard = clipboard;
        _player = player;
        _history = history;
        _text = text;
        _history.Changed += (_, _) => RefreshSaveState();
        Sounds.CollectionChanged += (_, _) => RaiseCatalogChanged();
        ShownSounds.Filtered += () => ChosenSoundsChanged?.Invoke();
        RefreshRecentFiles();
    }

    public void Initialize(string? archive, string? referenceLevel)
    {
        var reference = referenceLevel ?? _settings.Current.ReferenceProject;
        if (!string.IsNullOrWhiteSpace(reference))
            LoadReference(reference);

        if (archive is not null)
            Open(archive);
    }

    public bool CanClose() => ConfirmDiscard();

    /// <summary>Starts a new catalog, after the user decided what happens to the unsaved changes of the old one.</summary>
    /// <returns>How it ended.</returns>
    public CommandEnd New()
    {
        if (!ConfirmDiscard())
            return CommandEnd.Cancelled;

        Clear();

        return CommandEnd.Done;
    }

    /// <summary>Opens a catalog.</summary>
    /// <param name="filename">The file to open, or <see langword="null"/> to ask the user.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd Open(string? filename = null)
    {
        if (!ConfirmDiscard())
            return CommandEnd.Cancelled;

        filename ??= _dialogs.OpenFile("Select archive to open", CatalogFilter, _settings.Current.LastCatalogPath);
        return filename is null ? CommandEnd.Cancelled : Run(() => Load(filename));
    }

    /// <summary>Opens a catalog as <see cref="Open"/> does, but tells only the caller when that fails.</summary>
    /// <param name="filename">The file to open.</param>
    /// <returns>How it ended.</returns>
    internal CommandEnd OpenQuietly(string filename)
        => ConfirmDiscard() ? RunQuietly(() => Load(filename)) : CommandEnd.Cancelled;

    /// <summary>Saves the catalog to a file, and tells only the caller when that fails. A number that is still being typed has to be taken over before.</summary>
    /// <param name="filename">The file.</param>
    /// <returns>How it ended.</returns>
    internal CommandEnd SaveQuietly(string filename)
        => RunQuietly(() => WriteArchive(filename));

    /// <summary>Loads the reference project as <see cref="LoadReference"/> does, but tells only the caller when that fails.</summary>
    /// <param name="filename">The file to load.</param>
    /// <returns>How it ended.</returns>
    internal CommandEnd LoadReferenceQuietly(string filename)
        => RunQuietly(() => ReadReference(filename));

    /// <summary>Saves the catalog to its file, and asks for one when it has none.</summary>
    /// <returns>How it ended.</returns>
    public CommandEnd Save() => SaveArchive(_currentArchive);

    /// <summary>Asks for a file and saves the catalog to it.</summary>
    /// <returns>How it ended.</returns>
    public CommandEnd SaveAs() => SaveArchive(null);

    private CommandEnd SaveArchive(string? filename)
    {
        CommitInput?.Invoke();

        filename ??= _dialogs.SaveFile("Save sound catalog to XML", "XML sound catalog|*.xml", _currentArchive);
        return filename is null ? CommandEnd.Cancelled : Run(() => WriteArchive(filename));
    }

    private void WriteArchive(string filename)
    {
        WadSounds.SaveToXml(filename, CreateArchive());
        _currentArchive = filename;
        _history.MarkSaved();
        AddRecent(filename);
        RefreshState();
        CatalogSaved?.Invoke();
    }

    // The catalog changes only once the file is read, so a file that cannot be read leaves it as it was.
    private void Load(string filename)
    {
        var archive = WadSounds.ReadFromFile(filename);

        Replace(() => Show(archive, filename));
    }

    private void Show(WadSounds archive, string filename)
    {
        ClearSounds();
        foreach (var sound in archive.SoundInfos.OrderBy(sound => sound.Id))
            Add(new SoundInfoViewModel(sound));

        _settings.Update(settings => settings with { LastCatalogPath = filename });
        bool isXml = Path.GetExtension(filename).Equals(".xml", StringComparison.OrdinalIgnoreCase);
        _currentArchive = isXml ? filename : null;
        SelectedSound = Sounds.FirstOrDefault();
        ResetHistory(isXml);
        if (isXml)
            AddRecent(filename);

        RefreshState();
    }

    private void Clear()
        => Replace(() =>
        {
            ClearSounds();
            _currentArchive = null;
            ResetHistory(isSaved: true);
            RefreshState();
        });

    /// <summary>Asks the user for the id of a new sound and adds it.</summary>
    /// <returns>How it ended.</returns>
    public CommandEnd AddSound()
    {
        int nextId = 0;
        while (Sounds.Any(sound => sound.Id == nextId))
            nextId++;

        var value = _dialogs.Prompt("Add new sound info", "Insert the ID of the new sound:", nextId.ToString());
        if (value is null)
            return CommandEnd.Cancelled;

        if (!int.TryParse(value, out int id) || id < 0)
            return Refuse("Insert a valid non-negative sound ID.");

        var existing = Sounds.FirstOrDefault(sound => sound.Id == id);
        if (existing is not null)
        {
            SelectedSound = existing;

            return Refuse("This sound ID is already assigned to " + existing.Name + ".");
        }

        CreateSound(id);

        return CommandEnd.Done;
    }

    /// <summary>Adds a sound with the defaults of a new sound and selects it, without asking the user.</summary>
    /// <param name="id">The id of the sound; it must not be negative or assigned already.</param>
    /// <returns>The new sound.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="id"/> is negative.</exception>
    /// <exception cref="InvalidOperationException">The id is assigned already.</exception>
    public SoundInfoViewModel CreateSound(int id)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(id);

        if (Sounds.Any(existing => existing.Id == id))
            throw new InvalidOperationException("The sound ID " + id + " is already assigned.");

        return Edit(() =>
        {
            var sound = new SoundInfoViewModel(new WadSoundInfo(id));
            Add(sound);
            SelectedSound = sound;

            return sound;
        });
    }

    /// <summary>Finds the sound with an id.</summary>
    /// <param name="id">The id of the sound.</param>
    /// <returns>The sound.</returns>
    /// <exception cref="InvalidOperationException">No sound has the id.</exception>
    public SoundInfoViewModel FindSound(int id)
        => Sounds.FirstOrDefault(sound => sound.Id == id) ?? throw new InvalidOperationException("No sound has the ID " + id + ".");

    /// <summary>Gives a sound another id as one change of the catalog; the sound keeps its place in the list, its properties and the selection.</summary>
    /// <param name="from">The id of the sound now.</param>
    /// <param name="to">The id that the sound gets; it must not be negative or assigned to another sound.</param>
    /// <returns>The sound with its new id; it is a new item of <see cref="Sounds"/> unless the ids are the same.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="to"/> is negative.</exception>
    /// <exception cref="InvalidOperationException">No sound has the id <paramref name="from"/>, or another sound has the id <paramref name="to"/>.</exception>
    public SoundInfoViewModel AssignId(int from, int to)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(to);

        var sound = FindSound(from);

        if (from == to)
            return sound;

        if (Sounds.Any(existing => existing.Id == to))
            throw new InvalidOperationException("The sound ID " + to + " is already assigned.");

        return Edit(() =>
        {
            var renumbered = new SoundInfoViewModel((sound.ToState() with { Id = to }).ToSoundInfo());
            bool wasSelected = ReferenceEquals(SelectedSound, sound);

            Unhook(sound);
            Hook(renumbered);
            Sounds[Sounds.IndexOf(sound)] = renumbered;

            if (wasSelected)
                SelectedSound = renumbered;

            return renumbered;
        });
    }

    /// <summary>Asks the user for a new id of the selected sound and gives it to the sound as one change of the catalog.</summary>
    /// <remarks>An id that is not a non-negative number, or that another sound has, is refused with a message that says why, and nothing changes.</remarks>
    /// <returns>How it ended.</returns>
    public CommandEnd ChangeId()
    {
        if (SelectedSound is not { } sound)
            return CommandEnd.NotPossible(NoSound);

        var value = _dialogs.Prompt(_text["~SoundTool.ChangeId.Title"], _text.Format("~SoundTool.ChangeId.Label", sound.Id, sound.Name), sound.Id.ToString());
        if (value is null)
            return CommandEnd.Cancelled;

        if (!int.TryParse(value, out int id) || id < 0)
            return Refuse(_text["~SoundTool.ChangeId.Invalid"]);

        var existing = Sounds.FirstOrDefault(other => other.Id == id && !ReferenceEquals(other, sound));
        if (existing is not null)
            return Refuse(_text.Format("~SoundTool.ChangeId.Taken", id, existing.Name));

        AssignId(sound.Id, id);

        return CommandEnd.Done;
    }

    /// <summary>Deletes the chosen sounds, after the user confirms.</summary>
    /// <returns>How it ended.</returns>
    public CommandEnd DeleteSounds()
    {
        // Nobody deletes a sound by hand that the list does not show.
        if (SelectedSound is { } hidden && !ShownSounds.IsShown(hidden))
            return Refuse(_text["~SoundTool.Main.DeleteHidden"]);

        IReadOnlyList<SoundInfoViewModel> selected = ChosenSounds;
        if (selected.Count == 0)
            return CommandEnd.NotPossible(NoSound);

        if (!_messages.ShowConfirmation("Do you really want to delete selected sound infos?", "Delete", defaultValue: true))
            return CommandEnd.Cancelled;

        Remove(selected);

        return CommandEnd.Done;
    }

    /// <summary>Selects the next sound that matches the search.</summary>
    /// <returns>How it ended.</returns>
    public CommandEnd FindNext()
    {
        ApplySearch?.Invoke();

        if (Sounds.Count == 0)
            return Refuse("No sounds present. Nothing to search.");

        int start = SelectedSound is null ? -1 : Sounds.IndexOf(SelectedSound);
        for (int offset = 1; offset <= Sounds.Count; offset++)
        {
            var sound = Sounds[(start + offset) % Sounds.Count];
            if (IsFound(sound))
            {
                SelectedSound = sound;

                return CommandEnd.Done;
            }
        }

        return CommandEnd.NotPossible("No sound matches the search.");
    }

    /// <summary>Loads the reference project.</summary>
    /// <param name="filename">The file to load, or <see langword="null"/> to ask the user.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd LoadReference(string? filename = null)
    {
        filename ??= _dialogs.OpenFile("Open Tomb Editor reference project", "Tomb Editor project|*.prj2");
        if (filename is null)
            return CommandEnd.Cancelled;

        return File.Exists(filename) ? Run(() => ReadReference(filename)) : CommandEnd.Failed("The file does not exist: " + filename);
    }

    private void ReadReference(string filename)
    {
        var level = Prj2Loader.LoadFromPrj2(filename, null, CancellationToken.None,
            new Prj2Loader.Settings { IgnoreTextures = true, IgnoreWads = true });
        _settings.Update(settings => settings with { ReferenceProject = filename });
        SetReferenceLevel(level);
    }

    public void UnloadReference()
    {
        _settings.Update(settings => settings with { ReferenceProject = string.Empty });
        SetReferenceLevel(null);
    }

    /// <summary>Plays the preview of the selected sound. It throws when the sound cannot be played, and shows nothing.</summary>
    public void Play()
    {
        if (_referenceLevel is not null && SelectedSound is not null)
            _player.Play(_referenceLevel, SelectedSound.ToSound());
    }

    /// <summary>Stops the preview. It throws when the player fails, and shows nothing.</summary>
    public void Stop() => _player.Stop();

    // The reference project is loaded by LoadReference; the tests of the commands set one without a project file.
    internal void SetReferenceLevel(Level? level)
    {
        _referenceLevel = level;
        RefreshState();
        ReferenceLevelChanged?.Invoke();
    }

    /// <summary>Asks the user for the name of a sample and gives it to the selected sound.</summary>
    /// <returns>How it ended.</returns>
    public CommandEnd AddSample()
    {
        if (SelectedSound is null)
            return CommandEnd.NotPossible(NoSound);

        var name = _dialogs.Prompt("New sample", "Insert the sample filename without the .wav extension:");
        if (string.IsNullOrWhiteSpace(name))
            return CommandEnd.Cancelled;

        var sound = SelectedSound;
        string fileName = WithWavExtension(name);

        Edit(() => sound.Samples.Add(new SampleViewModel(fileName)));
        ResolveSamples();

        return CommandEnd.Done;
    }

    /// <summary>Asks the user for sample files and gives them to the selected sound.</summary>
    /// <returns>How it ended.</returns>
    public CommandEnd BrowseSamples()
    {
        if (SelectedSound is null)
            return CommandEnd.NotPossible(NoSound);

        var sound = SelectedSound;
        string[] files = _dialogs.OpenSamples(GetFirstReferenceSamplePath());

        Edit(() => AddSamples(sound, files));

        ResolveSamples();
        if (FindSamplesOutsideReference(sound) is { Length: > 0 })
            Warn("Some samples are outside the reference project's sample paths. Copy them to a sample path or update the reference project.");

        return files.Length == 0 ? CommandEnd.Cancelled : CommandEnd.Done;
    }

    // A sample is named by the file name of its file, and a name that the sound has already is not added again.
    private static void AddSamples(SoundInfoViewModel sound, IEnumerable<string> files)
    {
        foreach (var file in files)
        {
            var name = Path.GetFileName(file);

            if (!sound.Samples.Any(sample => sample.FileName.Equals(name, StringComparison.OrdinalIgnoreCase)))
                sound.Samples.Add(new SampleViewModel(name));
        }
    }

    private string[]? FindSamplesOutsideReference(SoundInfoViewModel sound)
    {
        var paths = _referenceLevel?.Settings.GetRecursiveListOfSoundPaths();

        return paths is null ? null : [.. sound.Samples.Select(sample => sample.FileName).Where(name => WadSounds.TryGetSamplePath(paths, name) is null)];
    }

    private string? GetFirstReferenceSamplePath()
    {
        var settings = _referenceLevel?.Settings;
        var firstPath = settings?.WadSoundPaths.FirstOrDefault();

        return settings is null || firstPath is null ? null : settings.MakeAbsolute(firstPath.Path);
    }

    public CommandEnd DeleteSample()
    {
        SampleViewModel[] selected = SelectedSamples.Count > 0 ? [.. SelectedSamples] : SelectedSample is null ? [] : [SelectedSample];

        if (SelectedSound is not { } sound || selected.Length == 0)
            return CommandEnd.NotPossible("No sample is selected.");

        Edit(() =>
        {
            foreach (var sample in selected)
                sound.Samples.Remove(sample);
        });

        return CommandEnd.Done;
    }

    /// <summary>Puts the selected sound on the clipboard. It throws when the clipboard cannot be used, and shows nothing.</summary>
    public void Copy()
    {
        if (SelectedSound is null)
            return;

        using var stream = new MemoryStream();
        new XmlSerializer(typeof(WadSoundInfo)).Serialize(stream, SelectedSound.ToSound());
        _clipboard.SetSound(stream.ToArray());
    }

    /// <summary>Replaces the selected sound with the one on the clipboard, keeping its id. It throws when the clipboard cannot be used or holds no valid sound, and shows nothing.</summary>
    /// <returns>How it ended.</returns>
    public CommandEnd Paste()
    {
        if (SelectedSound is null || _clipboard.GetSound() is not { } data)
            return CommandEnd.NotPossible("The clipboard has no sound.");

        using var stream = new MemoryStream(data, false);
        if (new XmlSerializer(typeof(WadSoundInfo)).Deserialize(stream) is not WadSoundInfo sound)
            return CommandEnd.NotPossible("The clipboard has no sound.");

        sound.Id = SelectedSound.Id;
        ReplaceSelected(sound);

        return CommandEnd.Done;
    }

    public void Reset()
    {
        if (SelectedSound is null)
            return;

        var sound = new WadSoundInfo(SelectedSound.Id)
        {
            Name = SelectedSound.Name,
            Samples = [.. SelectedSound.Samples.Select(sample => new WadSample(sample.FileName))]
        };
        ReplaceSelected(sound);
    }

    public void IncludeAll() => SetIndexed(Sounds, true);

    public void ExcludeAll() => SetIndexed(Sounds, false);

    public void ClearRecent()
    {
        _settings.Update(settings => settings with { RecentFiles = [] });
        RefreshRecentFiles();
    }

    public CommandEnd ShowOptions() => CommandEnd.FromWindow(_dialogs.ShowOptions());

    public void ShowAbout() => _dialogs.ShowAbout();

    public CommandEnd Exit() => CommandEnd.FromWindow(_dialogs.Close());

    // A sound that is renamed so that the search no longer finds it stays in the list until the text of the search changes.
    private bool IsFound(SoundInfoViewModel sound)
        => sound.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase) || sound.Id.ToString().Contains(SearchText);

    partial void OnSearchTextChanged(string value) => ShownSounds.Refresh();

    // The number belongs to the sound that is left.
    partial void OnSelectedSoundChanging(SoundInfoViewModel? value) => CommitInput?.Invoke();

    partial void OnSelectedSoundChanged(SoundInfoViewModel? value)
    {
        SelectedSample = null;
        EndEditRun();
        OnPropertyChanged(nameof(HasSelection));
        ResolveSamples();
        ShownSounds.ShowChosen();

        // The user chooses only sounds that the list shows, so this one is new, or a command or an undo step chose it.
        if (value is not null && !ShownSounds.IsShown(value))
            SearchText = string.Empty;

        ChosenSoundsChanged?.Invoke();
    }

    private bool ConfirmDiscard()
    {
        CommitInput?.Invoke();

        if (!IsDirty)
            return true;

        var result = _messages.ShowConfirmation("Save changes to the current catalog?", "Unsaved changes", 1, 0, -1, 1);
        return result == 0 || result == 1 && SaveArchive(_currentArchive).IsDone;
    }

    /// <summary>Copies the catalog as it is now.</summary>
    /// <returns>The copy, in the order of the ids.</returns>
    internal WadSounds CreateArchive()
    {
        var archive = new WadSounds();
        archive.SoundInfos.AddRange(Sounds.OrderBy(sound => sound.Id).Select(sound => sound.ToSound()));
        return archive;
    }

    private void Add(SoundInfoViewModel sound)
    {
        Hook(sound);
        Sounds.Add(sound);
    }

    private void ClearSounds()
    {
        foreach (var sound in Sounds)
            Unhook(sound);

        Sounds.Clear();
        SelectedSound = null;
        SearchText = string.Empty;
    }

    private void ReplaceSelected(WadSoundInfo sound)
    {
        if (SelectedSound is not { } selected)
            return;

        Edit(() => selected.Apply(new SoundInfoViewModel(sound).ToState()));
    }

    private void SetIndexed(IReadOnlyCollection<SoundInfoViewModel> sounds, bool indexed)
    {
        if (sounds.All(sound => sound.Indexed == indexed))
            return;

        Edit(() =>
        {
            foreach (var sound in sounds)
                sound.Indexed = indexed;
        });
    }

    // The selection stays on a sound that is kept, and moves to the sound that takes the place in the list when the selected one goes.
    private void Remove(IReadOnlyCollection<SoundInfoViewModel> sounds)
    {
        SoundInfoViewModel? next = FindSelectionWithout(sounds);

        Edit(() =>
        {
            foreach (var sound in sounds)
            {
                Unhook(sound);
                Sounds.Remove(sound);
            }

            SelectedSound = next;
        });
    }

    // The next sound of the list that stays, or the one before when none follows. A sound that the search hides comes last.
    private SoundInfoViewModel? FindSelectionWithout(IReadOnlyCollection<SoundInfoViewModel> removed)
    {
        if (SelectedSound is { } selected && !removed.Contains(selected))
            return selected;

        List<SoundInfoViewModel> shown = [.. GetShownSounds?.Invoke() ?? Sounds.OrderBy(static sound => sound.Id)];
        int index = SelectedSound is null ? 0 : Math.Max(0, shown.IndexOf(SelectedSound));

        return shown.Skip(index).Concat(shown.Take(index).Reverse()).Concat(Sounds.OrderBy(static sound => sound.Id)).FirstOrDefault(sound => !removed.Contains(sound));
    }

    private static string WithWavExtension(string name)
        => name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) ? name : name + ".wav";

    private void SoundChanged(object? sender, EventArgs e)
    {
        if (ReferenceEquals(sender, SelectedSound))
            ResolveSamples();

        RaiseCatalogChanged();
    }

    // The title, the status and the availability of Save follow the history, which says whether the catalog is at the state of the file.
    private void RefreshSaveState()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(CanSave));
    }

    private void RefreshState()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(HasReferenceLevel));
        RefreshSaveState();
        ResolveSamples();
        RefreshRecentFiles();
    }

    private void ResolveSamples()
    {
        if (SelectedSound is null)
            return;

        var paths = _referenceLevel?.Settings.GetRecursiveListOfSoundPaths();
        foreach (var sample in SelectedSound.Samples)
            sample.ResolvedPath = paths is null ? string.Empty : WadSounds.TryGetSamplePath(paths, sample.FileName) ?? "[not found]";
    }

    private void AddRecent(string filename)
    {
        // The change may run again on a file that another instance changed, and then it must stamp the same time.
        var opened = DateTime.UtcNow;

        _settings.Update(settings => settings with { RecentFiles = RecentFileList.Open(settings.RecentFiles, filename, opened, SoundToolSettings.MaxRecentFiles) });
        RefreshRecentFiles();
    }

    private void RefreshRecentFiles()
    {
        RecentFiles.Clear();
        OnPropertyChanged(nameof(HasRecentFiles));

        foreach (var file in RecentFileList.NewestFirst(_settings.Current.RecentFiles).Where(file => file != _currentArchive && File.Exists(file)))
            RecentFiles.Add(file);

        OnPropertyChanged(nameof(HasRecentFiles));
    }

    // Runs the work of a command and tells the user when it failed.
    private CommandEnd Run(Action action)
    {
        CommandEnd end = RunQuietly(action);

        if (!end.IsDone)
            _messages.ShowError(end.Reason ?? string.Empty, "SoundTool");

        return end;
    }

    private static CommandEnd RunQuietly(Action action)
    {
        try
        {
            action();

            return CommandEnd.Done;
        }
        catch (Exception exception)
        {
            Logger.Error(exception, "SoundTool operation failed.");

            return CommandEnd.Failed(exception.Message);
        }
    }

    // Tells the user why a command does nothing.
    private CommandEnd Refuse(string message)
    {
        Warn(message);

        return CommandEnd.NotPossible(message);
    }

    private void Warn(string message)
    {
        Logger.Warn(message);
        _messages.ShowInformation(message, "SoundTool");
    }
}
