using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Threading;
using TombEditor.Lighting;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Threading;

namespace TombEditor.Documents;

/// <summary>
/// The level document of one level session (<see cref="ILevelDocument"/>). It holds the unsaved flag of the level, which every change that it announces sets; the level is the one
/// of its session.
/// </summary>
public sealed class LevelDocument : ILevelDocument, IDisposable
{
    private readonly LevelSession _session;
    private readonly ISettings _settings;
    private readonly ILevelLighting _lighting;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher? _dispatcher;

    private volatile bool _hasUnsavedChanges;
    private int _changeNumber;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelDocument"/> class for the level of a session, with no unsaved changes.
    /// </summary>
    /// <param name="session">The level session, whose level this is the document of.</param>
    /// <param name="settings">The settings, which give the step height and the quality of the light preview.</param>
    /// <param name="lighting">The lighting of the session, which lights the rooms again when new level settings give the lights another quality.</param>
    /// <param name="messenger">The messenger of the program, on which the changes are announced.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, on which the changes are announced; without one, they are announced on the thread that announces them.</param>
    public LevelDocument(LevelSession session, ISettings settings, ILevelLighting lighting, IMessenger messenger, IUiDispatcher? dispatcher = null)
    {
        _session = session;
        _settings = settings;
        _lighting = lighting;
        _messenger = messenger;
        _dispatcher = dispatcher;
    }

    /// <inheritdoc/>
    public Level Level => _session.Level;

    /// <inheritdoc/>
    public bool HasUnsavedChanges => _hasUnsavedChanges;

    /// <inheritdoc/>
    public int ChangeNumber => Volatile.Read(ref _changeNumber);

    /// <inheritdoc/>
    public bool IsPreciseGeometryAllowed
        => Level.Settings.Engine.Sectors.HasFineHeights || _settings.Get(GeneralSettings.EnableStepHeightControlsForUnsupportedEngines);

    /// <inheritdoc/>
    public int IncrementReference
        => IsPreciseGeometryAllowed ? _settings.Get(GeneralSettings.StepHeight) : Level.FullClickHeight;

    /// <inheritdoc/>
    public void MarkChanged()
        => SetUnsavedChanges(true);

    /// <inheritdoc/>
    public void MarkChoiceChanged()
        => SetUnsavedChanges(true, isChoice: true);

    /// <inheritdoc/>
    public void MarkSaved()
        => SetUnsavedChanges(false);

    /// <inheritdoc/>
    public void Announce<TChange>(TChange change) where TChange : class, ILevelChange
    {
        if (_dispatcher.IsUiThread())
            AnnounceHere(change);
        else
            AnnounceOnUiThread(change);
    }

    // A method of its own, because the lambda makes an object as soon as its method is entered.
    private void AnnounceOnUiThread<TChange>(TChange change) where TChange : class, ILevelChange
        => _dispatcher.RunOnUiThread(() => AnnounceHere(change));

    private void AnnounceHere<TChange>(TChange change) where TChange : class, ILevelChange
    {
        if (_isDisposed)
            return;

        SetUnsavedChanges(true, change);
        _messenger.SendThroughSession(change, _session);
    }

    /// <inheritdoc/>
    public void AnnounceFileName()
    {
        if (!_isDisposed)
            _dispatcher.RunOnUiThread(() => _messenger.SendThroughSession(new LevelFileNameChangedMessage(), _session));
    }

    /// <inheritdoc/>
    public void UpdateLevelSettings(LevelSettings newSettings)
    {
        if (_isDisposed)
            return;

        Level level = Level;
        LevelSettings previous = level.Settings;
        LevelSettingsChanges changes = LevelSettingsChanges.Between(previous, newSettings);
        var changedObjects = new List<ObjectInstance>();
        var changedRooms = new List<Room>();

        level.ApplyNewLevelSettings(newSettings, changedObjects.Add, changedRooms.Add);

        _messenger.SendThroughSession(new LevelSettingsAppliedMessage(previous, level.Settings, changes, changedObjects), _session);
        changedRooms.ForEach(this.AnnounceRoomTextureChange);
        AnnounceParts(changes, changedObjects);
        MarkChanged();

        // Last, so that the tools that react to it see the state that the messages before announced.
        if (!ReferenceEquals(previous, level.Settings))
            _messenger.Send(new LevelSettingsReplacedMessage(previous, level.Settings));
    }

    /// <summary>
    /// Ends the document with its session: it sends nothing more and applies no settings.
    /// </summary>
    public void Dispose()
        => _isDisposed = true;

    // Announces the parts of the settings that an apply changed, for the parts of the program that follow one of these and not the settings: the objects first, as their model is gone
    // before the list of the models is heard, then the lists, the file and the engine. The watcher of the level files heard of the apply itself, so no list asks it to follow.
    private void AnnounceParts(LevelSettingsChanges changes, IReadOnlyList<ObjectInstance> changedObjects)
    {
        foreach (ObjectInstance instance in changedObjects)
            Announce(new ObjectChangedMessage(instance.Room, instance, ObjectChangeType.Change));

        if (changes.ImportedGeometries)
            Announce(new LoadedImportedGeometriesChangedMessage(WatchFiles: false));

        if (changes.Textures)
            Announce(new LoadedTexturesChangedMessage(TextureToSelect: null, WatchFiles: false));

        if (changes.Wads)
            Announce(new LoadedWadsChangedMessage(WatchFiles: false));

        if (changes.SoundCatalogs)
            Announce(new LoadedSoundCatalogsChangedMessage(WatchFiles: false));

        if (changes.AnimatedTextures)
            Announce(new AnimatedTexturesChangedMessage());

        if (changes.MergedStatics)
            Announce(new MergedStaticsChangedMessage());

        if (changes.LevelFile)
            AnnounceFileName();

        if (changes.GameVersion)
            Announce(new GameVersionChangedMessage());

        // The preview shows the quality of the lights only when it is of high quality itself.
        if (changes.LightQuality && _settings.Get(ViewportSettings.HighQualityLightPreview))
            _lighting.UpdateRooms(Level.ExistingRooms);
    }

    private void SetUnsavedChanges(bool value, ILevelChange? change = null, bool isChoice = false)
    {
        if (_isDisposed)
            return;

        Interlocked.Increment(ref _changeNumber);

        if (value != _hasUnsavedChanges)
        {
            _hasUnsavedChanges = value;
            _messenger.Send(new UnsavedChangesChangedMessage(!value, value));
        }

        if (value)
            _messenger.SendThroughSession(new LevelChangedMessage(change, isChoice), _session);
    }
}
