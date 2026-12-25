#nullable enable

using System;
using TombEditor.Documents;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.WPF.Dialogs;

namespace TombEditor.Commands.Objects;

/// <summary>
/// Edits an object in its window. The window writes to the object, also what the user only tries out, such as a color; everything that it changed is one undo step when it is accepted.
/// A window that is canceled, or accepted without a change, leaves no step.
/// </summary>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
internal sealed class ObjectWindowEditing(ILevelDocument document, EditorUndoManager history)
{
    /// <summary>Shows the window of an object and records what it changed.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object, of a kind that <see cref="ObjectStateCaptures.OfWindow"/> knows.</param>
    /// <param name="viewModel">The view model of the window, which writes to the object when it is accepted and takes back what was tried out when it is not.</param>
    /// <param name="owner">The owner of the window.</param>
    /// <param name="newSettings">Gives the level settings that an accepted window applies with the object, or <see langword="null"/> when the window edits the object alone.</param>
    public static void Edit(Editor editor, ObjectInstance instance, DialogViewModel viewModel, IWindowOwner? owner, Func<LevelSettings>? newSettings = null)
        => Edit(editor, instance, viewModel, () => DialogHost.Show(viewModel, owner), newSettings);

    /// <summary>Edits an object with a view model.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object.</param>
    /// <param name="viewModel">The view model.</param>
    /// <param name="show">Shows the window and returns when it is closed.</param>
    /// <param name="newSettings">Gives the level settings that an accepted window applies with the object, or <see langword="null"/>.</param>
    internal static void Edit(Editor editor, ObjectInstance instance, DialogViewModel viewModel, Action show, Func<LevelSettings>? newSettings = null)
        => editor.Service<ObjectWindowEditing>().Edit(instance, viewModel, show, newSettings);

    /// <summary>Edits an object with a view model.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="viewModel">The view model.</param>
    /// <param name="show">Shows the window and returns when it is closed.</param>
    /// <param name="newSettings">Gives the level settings that an accepted window applies with the object, or <see langword="null"/>.</param>
    public void Edit(ObjectInstance instance, DialogViewModel viewModel, Action show, Func<LevelSettings>? newSettings = null)
    {
        Func<ObjectState> capture = ObjectStateCaptures.OfWindow(instance) ?? throw new ArgumentException("The object has no window that is edited here.", nameof(instance));
        var before = new ObjectStateUndoInstance(history, instance, capture);

        show();

        if (viewModel.DialogResult is not true)
            return;

        bool changed = before.HasChanged();

        if (newSettings is not null)
            history.UpdateLevelSettingsWithUndo(newSettings(), changed ? [before] : []);
        else if (changed)
            history.Push(before);

        if (changed)
            document.AnnounceObjectChange(instance, ObjectChangeType.Change);
    }
}
