#nullable enable

using TombEditor.LevelResources;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Services;

namespace TombEditor.Texturing;

/// <summary>
/// The files of the level textures that the user asks for in the texture panel and in the texture maps, each with its dialog.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="files">Adds and removes the textures of the level.</param>
/// <param name="replacement">Asks for another file of a texture.</param>
internal sealed class LevelTextureRequests(LevelSession session, LevelTextureFiles files, ResourceReplacement replacement)
{
    /// <summary>Asks the user for new textures.</summary>
    /// <param name="owner">The window that owns the dialog.</param>
    public void Add(IWindowOwner owner)
        => files.Add(owner);

    /// <summary>Asks the user for another file of a texture.</summary>
    /// <param name="owner">The window that owns the dialog.</param>
    /// <param name="texture">The texture.</param>
    public void Replace(IWindowOwner owner, LevelTexture texture)
        => replacement.Ask(owner, session.Level.Settings, texture);

    /// <summary>Removes a texture from the level when the user agrees.</summary>
    /// <param name="owner">The window that owns the dialog.</param>
    /// <param name="texture">The texture.</param>
    public void Remove(IWindowOwner owner, LevelTexture texture)
        => files.Remove(owner, texture);
}
