using TombLib.LevelData;

namespace TombEditor.Documents;

/// <summary>
/// Sent by the level document of the current level session (<see cref="ILevelDocument.Announce{TChange}"/>) after the list of textures of the level changed, or a texture of it was
/// loaded again.
/// </summary>
/// <param name="TextureToSelect">The texture that the texture panel shows now, such as one that was just added, or <see langword="null"/> to keep the one it shows.</param>
/// <param name="WatchFiles">Whether the watcher of the level files watches the files of the new list; <see langword="false"/> when the files are watched already, as after a reload
/// of one of them.</param>
public sealed record LoadedTexturesChangedMessage(LevelTexture? TextureToSelect, bool WatchFiles) : ILevelChange;
