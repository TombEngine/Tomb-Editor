#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using Nickelony.Toolkit.Undo;
using NLog;
using SoundTool.Commands;
using SoundTool.Services;
using SoundTool.Settings;
using SoundTool.Undo;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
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

namespace SoundTool.ViewModels;

/// <summary>
/// Coordinates catalog editing, sample preview and persistence independently of the view.
/// </summary>
/// <remarks>
/// <para>
/// The public methods are the operations of the application. Menus, buttons, keys and agents reach them only through the commands of
/// <see cref="SoundToolCommandContributor"/>, so every run goes through the command host; the program calls <see cref="Initialize"/> at startup and the window calls
/// <see cref="CanClose"/> when it closes, which are not commands.
/// </para>
/// <para>
/// An operation of a command of the kind Action or Query throws when it fails and never opens a dialog or a message, so an agent that runs it never waits for the user:
/// the host reports the failure as the failed run, and the window shows it to the user when the run came from the UI. Only the operations of Interactive commands ask the user and
/// show their own errors.
/// </para>
/// </remarks>
public partial class MainViewModel : ObservableObject
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private const string CatalogFilter = "Sound catalogs|*.xml;*.txt;*.sfx|XML sound catalogs|*.xml|Legacy sound catalogs|*.txt|Compiled TRLE sound files|*.sfx";
    private static readonly string[] s_catalogExtensions = [".xml", ".txt", ".sfx"];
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

    /// <summary>Gets or sets the sounds that are selected in the list. The search can hide some of them.</summary>
    public IReadOnlyList<SoundInfoViewModel> SelectedSounds { get; set; } = [];

    /// <summary>Gets or sets what lists the sounds in the order that the user sees them, or <see langword="null"/> for the order of the ids.</summary>
    public Func<IEnumerable<SoundInfoViewModel>>? GetShownSounds { get; set; }

    /// <summary>Gets or sets what takes over the number that is still being typed, before another sound is selected and before the catalog is saved or closed.</summary>
    public Action? CommitInput { get; set; }

    /// <summary>Gets or sets the action that searches at once for a text that is still typed in the search box.</summary>
    public Action? ApplySearch { get; set; }

    public IReadOnlyList<SampleViewModel> SelectedSamples { get; set; } = [];
    public IReadOnlyList<LoopBehaviourOption> LoopBehaviours => LoopBehaviourOption.All;
    public bool HasSelection => SelectedSound is not null;
    public bool HasReferenceLevel => _referenceLevel is not null;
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

    /// <summary>Lists the catalog for an agent: the file, whether it has unsaved changes and each sound with its sample count.</summary>
    /// <returns>The summary, with the sounds in the order of their ids.</returns>
    public CatalogSummary GetCatalogSummary()
    {
        var sounds = Sounds.OrderBy(sound => sound.Id).ToArray();

        return new(
            _currentArchive,
            IsDirty,
            [.. sounds.Select(SoundSummary.From)],
            SoundFingerprint.Of([.. sounds.Select(sound => sound.ToState())]));
    }

    public void New()
    {
        if (!ConfirmDiscard())
            return;

        Clear();
    }

    /// <summary>Starts a new empty catalog without asking the user: the work of New without its question.</summary>
    /// <param name="discardUnsavedChanges">Whether the unsaved changes of the catalog may be dropped.</param>
    /// <exception cref="InvalidOperationException">The catalog has unsaved changes and <paramref name="discardUnsavedChanges"/> is <see langword="false"/>.</exception>
    public void CreateNew(bool discardUnsavedChanges)
    {
        RequireCanReplace(discardUnsavedChanges);
        Clear();
    }

    /// <summary>Opens a catalog.</summary>
    /// <param name="filename">The file to open, or <see langword="null"/> to ask the user.</param>
    public void Open(string? filename = null)
    {
        if (!ConfirmDiscard())
            return;

        filename ??= _dialogs.OpenFile("Select archive to open", CatalogFilter, _settings.Current.LastCatalogPath);
        if (filename is null)
            return;

        Run(() => Load(filename));
    }

    /// <summary>Opens a catalog without asking the user: the work of Open with a path and without its question.</summary>
    /// <param name="filename">The full path of an XML catalog, a legacy TXT catalog or a compiled SFX file.</param>
    /// <param name="discardUnsavedChanges">Whether the unsaved changes of the catalog may be dropped.</param>
    /// <exception cref="ArgumentException">The file has an extension that is not a catalog, or it is not a valid catalog.</exception>
    /// <exception cref="InvalidOperationException">The catalog has unsaved changes and <paramref name="discardUnsavedChanges"/> is <see langword="false"/>, or the content of the file is not a sound catalog.</exception>
    /// <exception cref="IOException">The file could not be read, for example because another program has locked it.</exception>
    public void OpenFile(string filename, bool discardUnsavedChanges)
    {
        if (!s_catalogExtensions.Contains(Path.GetExtension(filename), StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException("A sound catalog is an .xml, .txt or .sfx file, not \"" + filename + "\".", nameof(filename));

        RequireCanReplace(discardUnsavedChanges);

        Load(filename);
    }

    public void Save() => SaveArchive(_currentArchive);

    public void SaveAs() => SaveArchive(null);

    /// <summary>Saves the catalog to its XML file without asking the user.</summary>
    /// <exception cref="InvalidOperationException">The catalog has no XML file yet.</exception>
    public void SaveFile()
        => WriteArchive(_currentArchive ?? throw new InvalidOperationException("The catalog has no XML file yet: save it with a path first."));

    /// <summary>Saves the catalog to an XML file without asking the user; the catalog takes the file as its own.</summary>
    /// <param name="filename">The full path of the XML file; an existing file is replaced.</param>
    public void SaveFileAs(string filename)
        => WriteArchive(filename);

    private bool SaveArchive(string? filename)
    {
        CommitInput?.Invoke();

        filename ??= _dialogs.SaveFile("Save sound catalog to XML", "XML sound catalog|*.xml", _currentArchive);
        if (filename is null)
            return false;

        return Run(() => WriteArchive(filename));
    }

    private void WriteArchive(string filename)
    {
        WadSounds.SaveToXml(filename, CreateArchive());
        _currentArchive = filename;
        _history.MarkSaved();
        AddRecent(filename);
        RefreshState();
    }

    // The catalog changes only once the file is read, so a file that cannot be read leaves it as it was.
    private void Load(string filename)
    {
        var archive = WadSounds.ReadFromFile(filename);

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
    {
        ClearSounds();
        _currentArchive = null;
        ResetHistory(isSaved: true);
        RefreshState();
    }

    // The rule of the question of New and Open: a catalog with unsaved changes would lose them.
    private void RequireCanReplace(bool discardUnsavedChanges)
    {
        if (IsDirty && !discardUnsavedChanges)
            throw new InvalidOperationException("The catalog has unsaved changes. Save them first, or run the command again with discardUnsavedChanges after the user agreed to lose them.");
    }

    /// <summary>Asks the user for the id of a new sound and adds it.</summary>
    public void AddSound()
    {
        int nextId = 0;
        while (Sounds.Any(sound => sound.Id == nextId))
            nextId++;

        var value = _dialogs.Prompt("Add new sound info", "Insert the ID of the new sound:", nextId.ToString());
        if (value is null)
            return;

        if (!int.TryParse(value, out int id) || id < 0)
        {
            Warn("Insert a valid non-negative sound ID.");
            return;
        }

        var existing = Sounds.FirstOrDefault(sound => sound.Id == id);
        if (existing is not null)
        {
            SelectedSound = existing;
            Warn("This sound ID is already assigned to " + existing.Name + ".");
            return;
        }

        CreateSound(id);
    }

    /// <summary>Adds a sound with the defaults of a new sound and selects it, without asking the user.</summary>
    /// <param name="id">The id of the sound; it must not be negative or assigned already.</param>
    /// <param name="name">The name of the sound, or <see langword="null"/> or blank for the default name.</param>
    /// <param name="sampleFiles">The sample files of the sound, added as Browse adds them (see <see cref="AddSampleFiles(int, IReadOnlyList{string})"/>), or <see langword="null"/> for none.</param>
    /// <returns>The new sound.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="id"/> is negative.</exception>
    /// <exception cref="InvalidOperationException">The id is assigned already.</exception>
    public SoundInfoViewModel CreateSound(int id, string? name = null, IReadOnlyList<string>? sampleFiles = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(id);

        if (Sounds.Any(existing => existing.Id == id))
            throw new InvalidOperationException("The sound ID " + id + " is already assigned.");

        var info = new WadSoundInfo(id);
        if (!string.IsNullOrWhiteSpace(name))
            info.Name = name;

        return Edit(() =>
        {
            var sound = new SoundInfoViewModel(info);
            Add(sound);
            _ = AddSamples(sound, sampleFiles ?? []);
            SelectedSound = sound;

            return sound;
        });
    }

    /// <summary>Selects the sound with an id.</summary>
    /// <param name="id">The id of the sound.</param>
    /// <exception cref="InvalidOperationException">No sound has the id.</exception>
    public void SelectSound(int id)
        => SelectedSound = FindSound(id);

    /// <summary>Finds the sound with an id.</summary>
    /// <param name="id">The id of the sound.</param>
    /// <returns>The sound.</returns>
    /// <exception cref="InvalidOperationException">No sound has the id.</exception>
    public SoundInfoViewModel FindSound(int id)
        => Sounds.FirstOrDefault(sound => sound.Id == id) ?? throw new InvalidOperationException("No sound has the ID " + id + ".");

    /// <summary>Changes the properties and the samples of a sound as one change of the catalog, without asking the user and without moving the selection.</summary>
    /// <param name="id">The id of the sound.</param>
    /// <param name="change">Makes the new state of the sound from its state now. It keeps the id, and it throws, before anything changes, for a value that it refuses.</param>
    /// <returns>The sound, with its new state.</returns>
    /// <exception cref="InvalidOperationException">No sound has the id.</exception>
    /// <exception cref="ArgumentException">The new state has another id.</exception>
    public SoundInfoViewModel ChangeSound(int id, Func<SoundState, SoundState> change)
    {
        var sound = FindSound(id);
        var state = change(sound.ToState());

        if (state.Id != id)
            throw new ArgumentException("A change of the properties of a sound keeps its ID.", nameof(change));

        Edit(() => sound.Apply(state));

        return sound;
    }

    /// <summary>Replaces the samples of a sound with a list of file names, in order, as one change of the catalog.</summary>
    /// <param name="id">The id of the sound.</param>
    /// <param name="names">The file names of the samples; <c>.wav</c> is added to a name that does not end with it.</param>
    /// <returns>The sound, with its new samples.</returns>
    /// <exception cref="InvalidOperationException">No sound has the id.</exception>
    /// <exception cref="ArgumentException">A name is blank, names a folder or holds a character that a file name cannot have.</exception>
    public SoundInfoViewModel SetSamples(int id, IReadOnlyList<string> names)
    {
        string[] fileNames = [.. names.Select(ToSampleFileName)];

        return ChangeSound(id, state => state with { Samples = fileNames });
    }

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
    public void ChangeId()
    {
        if (SelectedSound is not { } sound)
            return;

        var value = _dialogs.Prompt(_text["~SoundTool.ChangeId.Title"], _text.Format("~SoundTool.ChangeId.Label", sound.Id, sound.Name), sound.Id.ToString());
        if (value is null)
            return;

        if (!int.TryParse(value, out int id) || id < 0)
        {
            Warn(_text["~SoundTool.ChangeId.Invalid"]);
            return;
        }

        var existing = Sounds.FirstOrDefault(other => other.Id == id && !ReferenceEquals(other, sound));
        if (existing is not null)
        {
            Warn(_text.Format("~SoundTool.ChangeId.Taken", id, existing.Name));
            return;
        }

        AssignId(sound.Id, id);
    }

    /// <summary>Removes sounds from the catalog as one change, without asking the user.</summary>
    /// <param name="ids">The ids of the sounds; every id must name a sound.</param>
    /// <exception cref="ArgumentException">The list is empty.</exception>
    /// <exception cref="InvalidOperationException">An id names no sound; nothing is removed then.</exception>
    public void RemoveSounds(IReadOnlyList<int> ids)
        => Remove(FindSounds(ids));

    /// <summary>Includes sounds in a MAIN.SFX file or excludes them, as one change of the catalog.</summary>
    /// <param name="ids">The ids of the sounds; every id must name a sound.</param>
    /// <param name="included">Whether the sounds are included.</param>
    /// <exception cref="ArgumentException">The list is empty.</exception>
    /// <exception cref="InvalidOperationException">An id names no sound; nothing changes then.</exception>
    public void SetIncluded(IReadOnlyList<int> ids, bool included)
        => SetIndexed(FindSounds(ids), included);

    public void DeleteSounds()
    {
        // Nobody deletes a sound by hand that the list does not show.
        if (SelectedSound is { } hidden && !ShownSounds.IsShown(hidden))
        {
            _messages.ShowInformation(_text["~SoundTool.Main.DeleteHidden"], "SoundTool");
            return;
        }

        SoundInfoViewModel[] selected = SelectedSounds.Count > 0 ? [.. SelectedSounds.Where(ShownSounds.IsShown)] : SelectedSound is null ? [] : [SelectedSound];
        if (selected.Length == 0 || !_messages.ShowConfirmation("Do you really want to delete selected sound infos?", "Delete", defaultValue: true))
            return;

        Remove(selected);
    }

    public void FindNext()
    {
        ApplySearch?.Invoke();

        if (Sounds.Count == 0)
        {
            _messages.ShowInformation("No sounds present. Nothing to search.", "SoundTool");
            return;
        }

        int start = SelectedSound is null ? -1 : Sounds.IndexOf(SelectedSound);
        for (int offset = 1; offset <= Sounds.Count; offset++)
        {
            var sound = Sounds[(start + offset) % Sounds.Count];
            if (IsFound(sound))
            {
                SelectedSound = sound;
                return;
            }
        }
    }

    public void LoadReference(string? filename = null)
    {
        filename ??= _dialogs.OpenFile("Open Tomb Editor reference project", "Tomb Editor project|*.prj2");
        if (filename is null || !File.Exists(filename))
            return;

        Run(() => ReadReference(filename));
    }

    /// <summary>Loads a Tomb Editor project as the reference project without asking the user: the work of Load reference project after its dialog.</summary>
    /// <param name="filename">The full path of the <c>.prj2</c> file.</param>
    /// <returns>The folders, with their subfolders, where the reference project finds the samples, in the order they are searched.</returns>
    public IReadOnlyList<string> OpenReference(string filename)
    {
        ReadReference(filename);

        return _referenceLevel?.Settings.GetRecursiveListOfSoundPaths() ?? [];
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
    }

    public void AddSample()
    {
        if (SelectedSound is null)
            return;

        var name = _dialogs.Prompt("New sample", "Insert the sample filename without the .wav extension:");
        if (!string.IsNullOrWhiteSpace(name))
        {
            var sound = SelectedSound;
            string fileName = WithWavExtension(name);

            Edit(() => sound.Samples.Add(new SampleViewModel(fileName)));
            ResolveSamples();
        }
    }

    public void BrowseSamples()
    {
        if (SelectedSound is null)
            return;

        var sound = SelectedSound;
        string[] files = _dialogs.OpenSamples(GetFirstReferenceSamplePath());

        _ = Edit(() => AddSamples(sound, files));

        ResolveSamples();
        if (FindSamplesOutsideReference(sound) is { Length: > 0 })
            Warn("Some samples are outside the reference project's sample paths. Copy them to a sample path or update the reference project.");
    }

    /// <summary>Adds sample files to a sound as one change of the catalog, as Browse adds the files that the user chose, without asking the user and without moving the selection.</summary>
    /// <param name="id">The id of the sound.</param>
    /// <param name="files">The sample files; the caller checked that each is a <c>.wav</c> file that exists.</param>
    /// <returns>The file names that were added and the ones that were skipped: a sample is named by the file name of its file, and a name that the sound has already is not added again.</returns>
    /// <exception cref="InvalidOperationException">No sound has the id.</exception>
    public SampleAddition AddSampleFiles(int id, IReadOnlyList<string> files)
    {
        var sound = FindSound(id);

        // A list whose names the sound has already changes nothing, so it is no step of the history.
        if (files.All(file => HasSample(sound, Path.GetFileName(file))))
            return new([], [.. files.Select(Path.GetFileName).OfType<string>()]);

        var addition = Edit(() => AddSamples(sound, files));

        ResolveSamples();

        return addition;
    }

    /// <summary>Finds the samples of a sound that the sound folders of the reference project do not hold, as Browse warns about them.</summary>
    /// <param name="id">The id of the sound.</param>
    /// <returns>The file names of those samples, in the order of the sound, or <see langword="null"/> while no reference project is loaded.</returns>
    /// <exception cref="InvalidOperationException">No sound has the id.</exception>
    public IReadOnlyList<string>? FindSamplesOutsideReference(int id)
        => FindSamplesOutsideReference(FindSound(id));

    // The rule of Browse: a sample is named by the file name of its file, and a name that the sound has already is not added again.
    private static SampleAddition AddSamples(SoundInfoViewModel sound, IEnumerable<string> files)
    {
        var added = new List<string>();
        var skipped = new List<string>();

        foreach (var file in files)
        {
            var name = Path.GetFileName(file);

            if (HasSample(sound, name))
            {
                skipped.Add(name);
                continue;
            }

            sound.Samples.Add(new SampleViewModel(name));
            added.Add(name);
        }

        return new(added, skipped);
    }

    private static bool HasSample(SoundInfoViewModel sound, string name)
        => sound.Samples.Any(sample => sample.FileName.Equals(name, StringComparison.OrdinalIgnoreCase));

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

    public void DeleteSample()
    {
        if (SelectedSound is null)
            return;

        SampleViewModel[] selected = SelectedSamples.Count > 0 ? [.. SelectedSamples] : SelectedSample is null ? [] : [SelectedSample];
        var sound = SelectedSound;

        Edit(() =>
        {
            foreach (var sample in selected)
                sound.Samples.Remove(sample);
        });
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
    public void Paste()
    {
        if (SelectedSound is null || _clipboard.GetSound() is not { } data)
            return;

        using var stream = new MemoryStream(data, false);
        if (new XmlSerializer(typeof(WadSoundInfo)).Deserialize(stream) is WadSoundInfo sound)
        {
            sound.Id = SelectedSound.Id;
            ReplaceSelected(sound);
        }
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

    public void ShowOptions() => _dialogs.ShowOptions();

    public void ShowAbout() => _dialogs.ShowAbout();

    public void Exit() => _dialogs.Close();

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
    }

    private bool ConfirmDiscard()
    {
        CommitInput?.Invoke();

        if (!IsDirty)
            return true;

        var result = _messages.ShowConfirmation("Save changes to the current catalog?", "Unsaved changes", 1, 0, -1, 1);
        return result == 0 || result == 1 && SaveArchive(_currentArchive);
    }

    private WadSounds CreateArchive()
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

    // Every id must name a sound, so a command that names one that is missing changes nothing.
    private SoundInfoViewModel[] FindSounds(IReadOnlyList<int> ids)
    {
        if (ids.Count == 0)
            throw new ArgumentException("Name at least one sound.", nameof(ids));

        int[] missing = [.. ids.Where(id => Sounds.All(sound => sound.Id != id)).Distinct()];

        if (missing.Length > 0)
            throw new InvalidOperationException("No sound has the ID " + string.Join(", ", missing) + ".");

        return [.. ids.Distinct().Select(FindSound)];
    }

    private static string WithWavExtension(string name)
        => name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) ? name : name + ".wav";

    // A sample is a file in one of the sound folders of a level, so it is named without a folder.
    private static string ToSampleFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("The name of a sample must not be blank.", nameof(name));

        if (Path.GetFileName(name) != name || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("The name of a sample is a file name without a folder: \"" + name + "\".", nameof(name));

        return WithWavExtension(name);
    }

    private void SoundChanged(object? sender, EventArgs e)
    {
        if (ReferenceEquals(sender, SelectedSound))
            ResolveSamples();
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

    private bool Run(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception exception)
        {
            Logger.Error(exception, "SoundTool operation failed.");
            _messages.ShowError(exception.Message, "SoundTool");
            return false;
        }
    }

    private void Warn(string message)
    {
        Logger.Warn(message);
        _messages.ShowInformation(message, "SoundTool");
    }
}

/// <summary>What the command <c>catalog.list</c> answers: the open catalog and its sounds.</summary>
/// <param name="File">The path of the XML catalog that is open, or <see langword="null"/> for a new or imported catalog that has no XML file yet.</param>
/// <param name="HasUnsavedChanges">Whether the catalog changed since it was opened or saved.</param>
/// <param name="Sounds">The sounds in the order of their ids.</param>
/// <param name="Fingerprint">The fingerprint of the sounds as they were read.</param>
public sealed record CatalogSummary(
    [property: Description("The path of the XML catalog that is open, or null for a new or imported catalog that has no XML file yet.")] string? File,
    [property: Description("Whether the catalog changed since it was opened or saved.")] bool HasUnsavedChanges,
    [property: Description("The sounds of the catalog, in the order of their ids.")] IReadOnlyList<SoundSummary> Sounds,
    [property: Description("The fingerprint of the sounds as this answer read them: sixteen hexadecimal digits that change whenever a sound is added, removed, renumbered or changed in any property or sample.")] string Fingerprint);

/// <summary>One sound in <see cref="CatalogSummary"/>.</summary>
/// <param name="Id">The id of the sound.</param>
/// <param name="Name">The name of the sound.</param>
/// <param name="SampleCount">The number of samples of the sound.</param>
/// <param name="Included">Whether the sound is included for MAIN.SFX.</param>
public sealed record SoundSummary(
    [property: Description("The id of the sound: the number that the level and the scripts play it by.")] int Id,
    [property: Description("The name of the sound.")] string Name,
    [property: Description("The number of samples of the sound; sound.get lists them.")] int SampleCount,
    [property: Description("Whether the sound is included in a MAIN.SFX file built for TR2 or TR3.")] bool Included)
{
    /// <summary>Summarizes a sound of the catalog.</summary>
    /// <param name="sound">The sound.</param>
    /// <returns>The summary.</returns>
    public static SoundSummary From(SoundInfoViewModel sound)
        => new(sound.Id, sound.Name, sound.Samples.Count, sound.Indexed);
}
