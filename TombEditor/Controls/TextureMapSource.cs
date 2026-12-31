#nullable enable

using TombEditor.Events;
using TombEditor.Sessions;
using TombEditor.Texturing;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Controls;

/// <summary>
/// What a texture map of the editor reads: the settings of the maps, the open level and its texture files.
/// </summary>
/// <param name="messages">The messages that change what the map shows.</param>
/// <param name="sessions">Holds the open level.</param>
/// <param name="settings">The settings.</param>
/// <param name="requests">Asks the user for the files of the textures.</param>
internal sealed class TextureMapSource(ViewMessages messages, ILevelSessionHost sessions, ISettings settings, ICurrent<LevelTextureRequests> requests)
{
    /// <summary>Gets the messages that change what the map shows.</summary>
    public ViewMessages Messages => messages;

    /// <summary>Gets the settings.</summary>
    public ISettings Settings => settings;

    /// <summary>Gets the open level, or <see langword="null"/> before the first one.</summary>
    public Level? Level => sessions.Current?.Level;

    /// <summary>Gets what asks the user for the files of the textures of the open level.</summary>
    public LevelTextureRequests Requests => requests.Value;
}
