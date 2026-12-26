using TombLib.Utils;

namespace TombEditor.Picks;

/// <summary>
/// Sent on the messenger of the program after the texture area that painting applies changed (<see cref="IPickService.SelectTexture"/>).
/// </summary>
/// <param name="Previous">The texture area before the change.</param>
/// <param name="Current">The texture area after the change. A recipient that needs the latest value reads <see cref="IPickService.Texture"/>: another recipient may have changed it again.</param>
public sealed record SelectedTextureChangedMessage(TextureArea Previous, TextureArea Current);
