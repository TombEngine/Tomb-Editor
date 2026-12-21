#nullable enable

using Nickelony.Toolkit.MessageBox;
using System.Collections.Generic;
using TombLib.Services;
using TombLib.Wad;

namespace WadTool.Services;

/// <summary>
/// The dialogs and windows that the interactive commands of WadTool open, and the main window that they act on. A command of the kind Action or Query never uses it.
/// </summary>
/// <remarks>
/// The dialogs that the operations of <see cref="WadActions"/> open themselves (the editors, the dialog of a new wad) still take the <see cref="Owner"/> as they always did; the pickers of
/// files and slots and the question of the copy come through this interface when the caller gives it.
/// A test registers a fake, which counts the requests and answers them.
/// </remarks>
public interface IWadToolDialogs
{
    /// <summary>Gets the owner of the dialogs, the main window; a window without a handle when there is none.</summary>
    IWindowOwner Owner { get; }

    /// <summary>Asks whether the changes of the destination should be saved before the wad is replaced or the program closes.</summary>
    /// <returns><see cref="MessageBoxOutcome.Yes"/> to save, <see cref="MessageBoxOutcome.No"/> to discard and <see cref="MessageBoxOutcome.Cancel"/> to stop.</returns>
    MessageBoxOutcome AskToSaveChanges();

    /// <summary>Asks whether the selected objects should be deleted.</summary>
    /// <returns><see langword="true"/> when the user agrees.</returns>
    bool ConfirmDeleteObjects();

    /// <summary>Asks for a wad to open.</summary>
    /// <param name="previousPath">The file that the wad of that kind has now, or <see langword="null"/>.</param>
    /// <param name="destination"><see langword="true"/> for the destination wad, <see langword="false"/> for the source wad.</param>
    /// <returns>The file, or <see langword="null"/> when the user cancels.</returns>
    string? PickWadToOpen(string? previousPath, bool destination);

    /// <summary>Asks for the file to save a wad to.</summary>
    /// <param name="currentPath">The file that the wad has now, or <see langword="null"/>.</param>
    /// <returns>The file, or <see langword="null"/> when the user cancels.</returns>
    string? PickWadToSave(string? currentPath);

    /// <summary>Asks for a slot of the destination wad, for a new object, a moved object or a copy.</summary>
    /// <param name="wad">The wad whose free slots the dialog offers.</param>
    /// <param name="currentId">The slot that the dialog starts on.</param>
    /// <param name="alreadyChosen">The slots that an earlier answer of the same run took, which the dialog hides; <see langword="null"/> for none.</param>
    /// <param name="allowedIds">The slots that the dialog may offer; <see langword="null"/> for every free slot.</param>
    /// <returns>The slot, or <see langword="null"/> when the user cancels.</returns>
    IWadObjectId? PickSlot(Wad2 wad, IWadObjectId currentId, List<uint>? alreadyChosen, IEnumerable<uint>? allowedIds);

    /// <summary>Asks whether an occupied slot of the destination should be replaced by the object that is copied into it.</summary>
    /// <param name="question">The text of the question, which names the slot.</param>
    /// <returns><see cref="MessageBoxOutcome.Yes"/> to replace, <see cref="MessageBoxOutcome.No"/> to choose another slot and <see cref="MessageBoxOutcome.Cancel"/> to stop.</returns>
    MessageBoxOutcome AskReplaceOccupiedSlot(string question);

    /// <summary>Asks whether the character object of a legacy wad, which the newer engine cannot use, should be replaced by the one of the reference wad when it is copied.</summary>
    /// <returns><see langword="true"/> to replace it.</returns>
    bool AskReplaceIncompatibleLara();

    /// <summary>Tells the user that the reference wad is missing, so the character object is copied as it is and does not work in the newer engine.</summary>
    void WarnReferenceWadMissing();

    /// <summary>Selects objects in the tree of the destination wad.</summary>
    /// <param name="ids">The ids to select.</param>
    void SelectInDestinationTree(IReadOnlyList<IWadObjectId> ids);

    /// <summary>Closes the main window, which asks about unsaved changes.</summary>
    void RequestClose();

    /// <summary>Shows the dialog of the options.</summary>
    void ShowOptions();

    /// <summary>Shows the About window.</summary>
    void ShowAbout();

    /// <summary>Shows the editor of the animated textures of the destination wad.</summary>
    void ShowAnimatedTextures();

    /// <summary>Shows the mesh editor for the destination wad.</summary>
    /// <param name="focusObjectId">The object that the editor starts on, or <see langword="null"/> for the first.</param>
    void ShowMeshEditor(IWadObjectId? focusObjectId);
}
