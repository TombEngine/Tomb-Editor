#nullable enable

using System;
using System.Collections.Generic;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor;

/// <summary>
/// One user action that changes the resources of the level (wads, sound catalogs, textures, imported geometry) in place. Begin it with
/// <see cref="Editor.BeginResourceChange"/> before the change and dispose it after the change: the disposal pushes the single undo
/// step of the action, together with the companion steps that were added, and pushes nothing if the settings did not change and there
/// is no companion.
/// </summary>
public sealed class ResourceChangeScope : IDisposable
{
    private readonly Editor _editor;
    private readonly Level _level;
    private readonly LevelSettingsSnapshot _before;
    private readonly List<UndoRedoInstance> _companions = [];
    private bool _disposed;

    internal ResourceChangeScope(Editor editor, LevelSettingsSnapshot before)
    {
        _editor = editor;
        _level = editor.Level;
        _before = before;
    }

    /// <summary>
    /// Adds a further undo step of the same user action, for example the placement of an object, which is pushed with the settings step.
    /// </summary>
    public void AddCompanion(UndoRedoInstance companion)
        => _companions.Add(companion);

    /// <summary>
    /// Pushes the undo step of the action. Disposing again does nothing, and neither does disposing after another level was opened.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        if (ReferenceEquals(_editor.Level, _level))
            _editor.UndoManager.PushLevelSettingsChanged(_before, _companions);
    }
}
