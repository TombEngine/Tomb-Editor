using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Documents;

/// <summary>
/// The level document of one level session (<see cref="ILevelDocument"/>). It holds the unsaved flag of the level, which every change that it announces sets; the level is the one
/// of its session.
/// </summary>
public sealed class LevelDocument : ILevelDocument, IDisposable
{
    private readonly LevelSession _session;
    private readonly ISettings _settings;
    private readonly IMessenger _messenger;

    private volatile bool _hasUnsavedChanges;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelDocument"/> class for the level of a session, with no unsaved changes.
    /// </summary>
    /// <param name="session">The level session, whose level this is the document of.</param>
    /// <param name="settings">The settings, which give the step height.</param>
    /// <param name="messenger">The messenger of the editor, on which the changes are announced.</param>
    public LevelDocument(LevelSession session, ISettings settings, IMessenger messenger)
    {
        _session = session;
        _settings = settings;
        _messenger = messenger;
    }

    /// <inheritdoc/>
    public Level Level => _session.Level;

    /// <inheritdoc/>
    public bool HasUnsavedChanges => _hasUnsavedChanges;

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
    public void MarkSaved()
        => SetUnsavedChanges(false);

    /// <inheritdoc/>
    public void Announce<TChange>(TChange change) where TChange : class, ILevelChange
    {
        if (_isDisposed)
            return;

        MarkChanged();
        _messenger.SendThroughSession(change, _session);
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

        level.ApplyNewLevelSettings(newSettings, changedObjects.Add);

        _messenger.SendThroughSession(new LevelSettingsAppliedMessage(previous, level.Settings, changes, changedObjects), _session);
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

    private void SetUnsavedChanges(bool value)
    {
        if (_isDisposed || value == _hasUnsavedChanges)
            return;

        _hasUnsavedChanges = value;
        _messenger.Send(new UnsavedChangesChangedMessage(!value, value));
    }
}
