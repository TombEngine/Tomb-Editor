#nullable enable

using System.Collections.Generic;
using TombLib.Services;
using TombLib.Wad;
using TombLib.Workbench.Commands;

namespace WadTool.Services;

/// <summary>
/// The windows that the interactive commands of WadTool open, and the main window that they act on. A command of the kind Action or Query never uses it.
/// </summary>
/// <remarks>
/// The questions of the commands (the files, the slots, the copy) are asked by the prompts of the main window; the item editors (through
/// <see cref="IEditorLauncher"/>) and the Lua properties open over the <see cref="Owner"/>. A test registers a fake, which counts the requests and answers them.
/// </remarks>
public interface IWadToolDialogs
{
    /// <summary>Gets the owner of the dialogs, the main window; a window without a handle when there is none.</summary>
    IWindowOwner Owner { get; }

    /// <summary>Selects objects in the tree of the destination wad.</summary>
    /// <param name="ids">The ids to select.</param>
    void SelectInDestinationTree(IReadOnlyList<IWadObjectId> ids);

    /// <summary>Closes the main window, which asks about unsaved changes.</summary>
    /// <returns><see langword="false"/> when the user kept it open.</returns>
    bool RequestClose();

    /// <summary>Shows the dialog of the options.</summary>
    /// <returns>Whether the user accepted it.</returns>
    bool ShowOptions();

    /// <summary>Shows the About window.</summary>
    void ShowAbout();

    /// <summary>Shows the editor of the animated textures of the destination wad.</summary>
    void ShowAnimatedTextures();

    /// <summary>Asks how and where to write the selected moveable to a 3D file, and writes it.</summary>
    /// <returns>How it ended; the file is written after that.</returns>
    CommandEnd ExportModel();

    /// <summary>Asks for the factors of the selected moveable or static of the destination, and resizes it.</summary>
    /// <returns>How it ended.</returns>
    CommandEnd ResizeModel();
}
