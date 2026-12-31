#nullable enable

using System;
using System.Linq;
using TombEditor.Sessions;
using TombLib.LevelData;

namespace TombEditor.Features.DockableViews.ItemPropertiesPanel;

/// <summary>
/// Makes the changes of the item properties panel undo steps. The panel writes a value to the object before it tells anyone, so the values are read ahead: when an object is shown and after
/// each change. Changes of one property that follow each other quickly, as a held button of a number box makes them, are one step.
/// </summary>
internal sealed class ItemPropertyUndo
{
    // The longest pause between two changes of one property that belong together.
    private const long PauseMilliseconds = 1000;

    private readonly ICurrent<EditorUndoManager> _history;
    private readonly Func<long> _clock;

    private ItemInstance? _item;
    private ObjectStateUndoInstance? _before;
    private ObjectStateUndoInstance? _lastStep;
    private string? _lastProperty;
    private long _lastChange;

    /// <summary>Creates the undo of one panel.</summary>
    /// <param name="history">The undo history of the open level.</param>
    /// <param name="clock">Gives the time in milliseconds, or <see langword="null"/> for the clock of the system.</param>
    public ItemPropertyUndo(ICurrent<EditorUndoManager> history, Func<long>? clock = null)
    {
        _history = history;
        _clock = clock ?? (static () => Environment.TickCount64);
    }

    /// <summary>Reads the values of the object that the panel shows from now on, or that something else changed.</summary>
    /// <param name="item">The object, or <see langword="null"/> when the panel shows none.</param>
    public void Track(ItemInstance? item)
    {
        _item = item;
        _before = item?.Room is null ? null : new ObjectStateUndoInstance(_history.Value, item, ObjectStateCaptures.LuaProperties(item));
    }

    /// <summary>Lets go of the objects and the steps of a level that was closed. No later change belongs to one of its steps.</summary>
    public void Forget()
        => (_item, _before, _lastStep, _lastProperty) = (null, null, null, null);

    /// <summary>Records what changed since the values were read; without a change there is no step.</summary>
    /// <param name="property">The property that the user changed.</param>
    public void Commit(string property)
    {
        if (_before is not { } step || !step.HasChanged())
            return;

        long now = _clock();

        // The step before is still the newest one: it holds the values from before the first of the changes, so it covers this one as well.
        bool continuesLastStep = _lastStep is not null && property == _lastProperty && now - _lastChange <= PauseMilliseconds
            && _history.Value.Bridge.NewestUndoStep?.Contains(_lastStep) == true;

        if (!continuesLastStep)
        {
            _history.Value.Push(step);
            _lastStep = step;
        }

        (_lastProperty, _lastChange) = (property, now);
        Track(_item);
    }
}
