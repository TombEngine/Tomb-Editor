#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;

namespace WadTool.Features.Dialogs.SpriteSequenceEditor;

/// <summary>The sprites of the editor at one time, which an undo step holds. The images are shared with the editor.</summary>
/// <param name="sprites">The rows in their order, each with its sprite.</param>
/// <param name="selected">The selected rows, the current one first.</param>
internal sealed class SpriteSequenceState(IReadOnlyList<(SpriteRowViewModel Row, WadSprite Sprite)> sprites, IReadOnlyList<SpriteRowViewModel> selected) : IEquatable<SpriteSequenceState>
{
    /// <summary>Gets the rows in their order, each with its sprite.</summary>
    public IReadOnlyList<(SpriteRowViewModel Row, WadSprite Sprite)> Sprites { get; } = sprites;

    /// <summary>Gets the selected rows, the current one first.</summary>
    public IReadOnlyList<SpriteRowViewModel> Selected { get; } = selected;

    /// <inheritdoc/>
    public bool Equals(SpriteSequenceState? other)
        => other is not null && Sprites.Count == other.Sprites.Count && Sprites.Zip(other.Sprites).All(static pair => IsSame(pair.First, pair.Second));

    /// <inheritdoc/>
    public override bool Equals(object? obj)
        => Equals(obj as SpriteSequenceState);

    /// <inheritdoc/>
    public override int GetHashCode()
        => Sprites.Count;

    private static bool IsSame((SpriteRowViewModel Row, WadSprite Sprite) first, (SpriteRowViewModel Row, WadSprite Sprite) second)
        => first.Row == second.Row && ReferenceEquals(first.Sprite.Texture, second.Sprite.Texture) && first.Sprite.Alignment == second.Sprite.Alignment;
}
