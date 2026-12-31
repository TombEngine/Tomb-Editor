#nullable enable

using CommunityToolkit.Mvvm.Input;
using System;
using System.Windows;
using System.Windows.Input;
using TombLib.Utils;
using TombLib.WPF.Input;

namespace WadTool.Editors;

/// <summary>The undo and the redo of an editor as its view needs them: the commands, their keys and the end of an edit that goes on.</summary>
public abstract class EditorHistory
{
    /// <summary>Initializes a new instance of the <see cref="EditorHistory"/> class.</summary>
    /// <param name="undoManager">The undo stack of the editor.</param>
    protected EditorHistory(UndoManager undoManager)
    {
        Edit = new ContinuedEdit(undoManager);
        UndoCommand = new RelayCommand(undoManager.Undo, () => undoManager.UndoPossible);
        RedoCommand = new RelayCommand(undoManager.Redo, () => undoManager.RedoPossible);

        undoManager.UndoStackChanged += (_, _) =>
        {
            UndoCommand.NotifyCanExecuteChanged();
            RedoCommand.NotifyCanExecuteChanged();
        };
    }

    /// <summary>Gets the command that takes the newest step back.</summary>
    public IRelayCommand UndoCommand { get; }

    /// <summary>Gets the command that does the step again that was undone last.</summary>
    public IRelayCommand RedoCommand { get; }

    /// <summary>Gets the edit whose next changes belong to the newest step.</summary>
    protected ContinuedEdit Edit { get; }

    /// <summary>Ends an edit that goes on, such as a drag, so that the next change is a step of its own.</summary>
    public void EndEdit()
        => Edit.End();

    /// <summary>
    /// Gives a view the undo keys, wherever its keyboard focus is, and ends an edit when the keyboard leaves its field or Enter takes over the value. A view that takes over typed numbers
    /// itself (<see cref="TypedNumber.CommitWithoutKeyboard"/>) does that first.
    /// </summary>
    /// <param name="view">The view.</param>
    /// <param name="find">Finds the history of the editor that the view shows now.</param>
    public static void Attach(UIElement view, Func<EditorHistory?> find)
    {
        EndEditsWithTheirField(view, () => find()?.EndEdit());

        view.PreviewKeyDown += (_, e) =>
        {
            if (e.Handled || e.KeyboardDevice.Modifiers != ModifierKeys.Control || e.Key is not (Key.Z or Key.Y) || find() is not { } history)
                return;

            // The number that is typed now can be the only thing to undo.
            TypedNumber.Commit();

            IRelayCommand command = e.Key == Key.Z ? history.UndoCommand : history.RedoCommand;

            if (command.CanExecute(null))
                command.Execute(null);

            e.Handled = true;
        };
    }

    /// <summary>Ends the undo step of an edit when the keyboard leaves the field or Enter takes over the value, so the next edit in the view is a step of its own.</summary>
    /// <param name="view">The view. Its fields take over their values before the edit ends.</param>
    /// <param name="endEdit">Ends the edit.</param>
    public static void EndEditsWithTheirField(UIElement view, Action endEdit)
    {
        view.AddHandler(Keyboard.LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((_, _) => endEdit()), true);
        view.AddHandler(Keyboard.KeyDownEvent, new KeyEventHandler((_, e) =>
        {
            if (e.Key == Key.Enter)
                endEdit();
        }), true);
    }
}
