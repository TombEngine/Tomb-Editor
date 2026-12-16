#nullable enable

using System;
using System.Collections.Generic;
using NLog;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor;

/// <summary>
/// One user action that changes the resources of the level (wads, sound catalogs, textures, imported geometry) in place. Begin it with
/// <see cref="Editor.BeginResourceChange"/> before the change and dispose it after the change: the disposal pushes the single undo
/// step of the action, together with the companion steps that were added, and pushes nothing if the settings did not change and there
/// is no companion. A scope that was begun without a level does nothing.
/// </summary>
public sealed class ResourceChangeScope : IDisposable
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly Editor _editor;
    private readonly Level? _level;
    private readonly LevelSettingsSnapshot? _before;
    private readonly IDisposable? _undoBlock;
    private readonly LegacyRunMark _runMark;
    private readonly List<UndoRedoInstance> _companions = [];
    private bool _disposed;
    private bool _failed;

    internal ResourceChangeScope(Editor editor, LevelSettingsSnapshot? before, IDisposable? undoBlock = null)
    {
        _editor = editor;
        _level = editor.Level;
        _before = before;
        _undoBlock = undoBlock;
        _runMark = editor.UndoManager.CaptureRun();
    }

    /// <summary>
    /// Adds a further undo step of the same user action, for example the placement of an object, which is pushed with the settings step.
    /// </summary>
    public void AddCompanion(UndoRedoInstance companion)
        => _companions.Add(companion);

    /// <summary>
    /// Ends the scope because the action of the caller failed with an exception, which the caller rethrows. The undo step of what
    /// was changed so far is pushed like in <see cref="Dispose"/>, but a failure to push is only logged, because the user is told
    /// about the failure of the action.
    /// </summary>
    public void Fail()
    {
        _failed = true;
        Dispose();
    }

    /// <summary>
    /// Pushes the undo step of the action and releases the undo block. Disposing again does nothing, and neither does disposing after
    /// another level was opened. A failure to push is logged and does not leave the method, so that it never replaces an exception
    /// that unwinds; the user is told that the action is not in the undo history, unless the scope ended through <see cref="Fail"/>.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        try
        {
            if (_before is not null && ReferenceEquals(_editor.Level, _level))
                _editor.UndoManager.PushLevelSettingsChanged(_before, _companions, _runMark);
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "The undo step of a change of the level resources could not be recorded.");

            if (!_failed)
                _editor.SendMessage("The action could not be added to the undo history.", PopupType.Warning);
        }
        finally
        {
            if (_undoBlock is not null)
            {
                _undoBlock.Dispose();
                _editor.EndBackgroundResourceChange();
            }
        }
    }
}
