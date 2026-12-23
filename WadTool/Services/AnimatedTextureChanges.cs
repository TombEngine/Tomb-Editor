#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Features.AnimatedTextures;
using WadTool.Controls;
using WadTool.Documents;
using WadTool.Sessions;

namespace WadTool.Services;

/// <summary>
/// Runs an editor of the animated texture sets of an open wad and marks the wad unsaved when the editor changed them. The editors write the sets in place and say nothing of what they
/// changed, and their edits are no undo step, so the mark is the only record that they have to be saved.
/// </summary>
internal static class AnimatedTextureChanges
{
    /// <summary>
    /// Shows the animated texture editor of TombLib.WPF as a modal window on the sets of a wad, which the main window and the mesh editor open, and marks the wad unsaved when the sets
    /// changed. The editor closes with its edits kept when the wad changes or leaves its role while it is open.
    /// </summary>
    /// <param name="session">The session of the wad.</param>
    /// <param name="messenger">The messenger of WadTool, on which the changes of the wad and of its role are announced.</param>
    /// <param name="configuration">The configuration, which the texture map reads and which places the window.</param>
    /// <param name="userTextures">The textures that the user loaded, which the editor offers besides those of the meshes.</param>
    /// <param name="owner">The window that owns the editor, or <see langword="null"/>.</param>
    public static void Edit(WadSession session, IMessenger messenger, Configuration configuration, List<WadTexture> userTextures, object? owner)
    {
        using var context = new WadToolAnimatedTexturesContext(session, messenger, userTextures);
        var textureMap = new WpfAnimatedTextureMapView(session.Wad, configuration);
        var viewModel = new AnimatedTexturesWindowViewModel(context, textureMap);

        Run(session, () => DialogHost.Show(viewModel, owner, new DialogPlacement(configuration, "FormAnimatedTextures")));
    }

    /// <summary>Runs the editor and marks the wad unsaved when the sets differ afterwards.</summary>
    /// <param name="session">The session of the wad that holds the sets.</param>
    /// <param name="editor">The editor, which returns when its window is closed.</param>
    /// <returns><see langword="true"/> when the sets changed and the wad was marked; a wad whose session ended while the editor ran is no longer open and is not marked.</returns>
    public static bool Run(WadSession session, Action editor)
    {
        var before = session.Wad.AnimatedTextureSets.ConvertAll(static set => set.Clone());

        editor();

        if (session.IsClosed || AnimatedTextureSet.AreSame(before, session.Wad.AnimatedTextureSets))
            return false;

        WadDocumentState.Of(session).MarkUnsaved();

        return true;
    }
}
