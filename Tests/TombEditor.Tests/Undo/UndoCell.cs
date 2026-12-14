using TombLib.Utils;

namespace TombEditor.Tests.Undo;

/// <summary>A number that changes and the steps that put it back, as the instances of the editor do: the redo instance is built before the undo runs.</summary>
internal sealed class Cell
{
    public int Value { get; private set; }

    public bool Valid { get; set; } = true;

    public List<string> Log { get; } = [];

    public void Set(int value)
        => Value = value;

    public UndoRedoInstance Instance(int restore, bool reversibleStep = true, Action? onUndo = null)
        => new CellInstance(this, restore, reversibleStep, onUndo);

    internal sealed class CellInstance : UndoRedoInstance
    {
        public CellInstance(Cell cell, int restore, bool reversibleStep, Action? onUndo)
        {
            Valid = () => cell.Valid;
            UndoAction = () =>
            {
                cell.Log.Add($"value {cell.Value} -> {restore}");
                cell.Value = restore;
                onUndo?.Invoke();
            };

            // Built when the redo is asked for, which is before the undo action runs: the state that it captures is the one that the undo is about to change.
            if (reversibleStep)
                RedoInstance = () => new CellInstance(cell, cell.Value, true, null);
        }
    }
}

/// <summary>An undo instance that a test fills in as it needs, for the cases that the cell does not make: a redo instance that throws, or that has no way back.</summary>
internal sealed class PlainInstance : UndoRedoInstance;
