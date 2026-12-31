#nullable enable

using System.Windows.Input;
using TombLib.LevelData;
using TombLib.Services;

namespace TombEditor.Features.DockableViews;

/// <summary>What the panels of the main window start and do not do themselves: the interactive commands and the windows in which the user edits something.</summary>
internal interface IPanelActions
{
    /// <summary>Gets the command that runs an interactive command.</summary>
    /// <param name="name">The name of the interactive command.</param>
    /// <returns>The command.</returns>
    ICommand GetCommand(string name);

    /// <summary>Lets the user edit an object in its window.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="owner">The window that owns the dialog.</param>
    void EditObject(ObjectInstance instance, IWindowOwner? owner);

    /// <summary>Lets the user edit the footstep sounds of a texture in their window.</summary>
    /// <param name="texture">The texture.</param>
    /// <param name="owner">The window that owns the dialog.</param>
    void EditTextureSounds(LevelTexture texture, IWindowOwner? owner);

    /// <summary>Lets the user edit the bump maps of a texture in their window.</summary>
    /// <param name="texture">The texture.</param>
    /// <param name="owner">The window that owns the dialog.</param>
    void EditBumpMaps(LevelTexture texture, IWindowOwner? owner);
}
