#nullable enable

using System;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.Features.Dialogs.ImportedGeometryEditor;
using TombEditor.Features.Dialogs.Portal;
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
/// <param name="windows">Makes and shows the windows.</param>
internal sealed class ObjectWindowEditing(ILevelDocument document, EditorUndoManager history, LevelWindows windows)
{
    /// <summary>Shows the window of an object and records what it changed.</summary>
    /// <typeparam name="TViewModel">The view model of the window, which writes to the object when it is accepted and takes back what was tried out when it is not.</typeparam>
    /// <param name="instance">The object, of a kind that <see cref="ObjectStateCaptures.OfWindow"/> knows.</param>
    /// <param name="owner">The owner of the window.</param>
    /// <returns><see langword="false"/> when the user cancelled.</returns>
    public bool Edit<TViewModel>(ObjectInstance instance, IWindowOwner? owner) where TViewModel : DialogViewModel
        => Edit(instance, windows.Create<TViewModel>(instance), owner);

    /// <summary>Shows the window of an object and records what it changed.</summary>
    /// <param name="instance">The object, of a kind that <see cref="ObjectStateCaptures.OfWindow"/> knows.</param>
    /// <param name="viewModel">The view model of the window.</param>
    /// <param name="owner">The owner of the window.</param>
    /// <returns><see langword="false"/> when the user cancelled.</returns>
    public bool Edit(ObjectInstance instance, DialogViewModel viewModel, IWindowOwner? owner)
        => Edit(instance, viewModel, () => windows.Show(viewModel, owner));

    /// <summary>Shows the window of an imported geometry, which edits the list of the geometries of the level too, and records what it changed.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="owner">The owner of the window.</param>
    /// <returns><see langword="false"/> when the user cancelled.</returns>
    public bool EditGeometry(ImportedGeometryInstance instance, LevelSettings settings, IWindowOwner? owner)
    {
        ImportedGeometryWindowViewModel viewModel = windows.Create<ImportedGeometryWindowViewModel>(instance, settings);

        return Edit(instance, viewModel, () => windows.Show(viewModel, owner), () => viewModel.NewLevelSettings);
    }

    /// <summary>Shows the window of a portal, which pushes its undo step itself.</summary>
    /// <param name="portal">The portal.</param>
    /// <param name="owner">The owner of the window.</param>
    /// <returns><see langword="false"/> when the user cancelled.</returns>
    public bool EditPortal(PortalInstance portal, IWindowOwner? owner)
    {
        if (!windows.Show(windows.Create<PortalWindowViewModel>(portal), owner))
            return false;

        document.AnnounceObjectChange(portal, ObjectChangeType.Change);

        return true;
    }

    /// <summary>Edits an object with a view model.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="viewModel">The view model.</param>
    /// <param name="show">Shows the window and returns when it is closed.</param>
    /// <param name="newSettings">Gives the level settings that an accepted window applies with the object, or <see langword="null"/>.</param>
    /// <returns><see langword="false"/> when the user cancelled.</returns>
    public bool Edit(ObjectInstance instance, DialogViewModel viewModel, Action show, Func<LevelSettings>? newSettings = null)
    {
        Func<ObjectState> capture = ObjectStateCaptures.OfWindow(instance) ?? throw new ArgumentException("The object has no window that is edited here.", nameof(instance));
        var before = new ObjectStateUndoInstance(history, instance, capture);

        show();

        if (viewModel.DialogResult is not true)
            return false;

        bool changed = before.HasChanged();

        if (newSettings is not null)
            history.UpdateLevelSettingsWithUndo(newSettings(), changed ? [before] : []);
        else if (changed)
            history.Push(before);

        if (changed)
            document.AnnounceObjectChange(instance, ObjectChangeType.Change);

        return true;
    }
}
