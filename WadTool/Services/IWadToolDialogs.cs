#nullable enable

using System.Collections.Generic;
using TombLib.Services;
using TombLib.Wad;

namespace WadTool.Services;

/// <summary>
/// The windows that the interactive commands of WadTool open, and the main window that they act on. A command of the kind Action or Query never uses it.
/// </summary>
/// <remarks>
/// The questions of the commands (the files, the slots, the copy) are asked by the prompts of the main window; the editors take the <see cref="Owner"/>. A test registers a fake, which
/// counts the requests and answers them.
/// </remarks>
public interface IWadToolDialogs
{
    /// <summary>Gets the owner of the dialogs, the main window; a window without a handle when there is none.</summary>
    IWindowOwner Owner { get; }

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
