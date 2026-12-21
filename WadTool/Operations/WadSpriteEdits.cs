#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TombLib.Utils;
using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>
/// The edits of the sprites of a sprite sequence that the sprite editor makes: a sprite from an image file, and a copy of the sequence with sprites added, replaced or removed. Every edit makes
/// a new instance of the sequence, so the instance in the wad and in the undo history stays as it was.
/// </summary>
internal static class WadSpriteEdits
{
    /// <summary>Makes a sprite of an image file as the sprite editor adds or replaces one, with black under its transparent pixels.</summary>
    /// <param name="path">The image file.</param>
    /// <param name="alignment">The alignment of the sprite; the editor gives <see cref="SpriteAlignment.New"/>.</param>
    /// <returns>The sprite.</returns>
    /// <exception cref="Exception">The file could not be read as an image (the exception of <see cref="ImageC.FromFile"/>).</exception>
    public static WadSprite Load(string path, SpriteAlignment alignment)
    {
        var sprite = new WadSprite { Texture = new WadTexture(ImageC.FromFile(path)) };

        alignment.Apply(ref sprite);
        sprite.Texture.Image.SetColorDataForTransparentPixels(new ColorC(0, 0, 0));

        return sprite;
    }

    /// <summary>Computes the fingerprint of the sprites of a sequence: what the indices name, the images in their order. The alignment is not part of it, so an alignment does not make the indices stale.</summary>
    /// <param name="sequence">The sequence.</param>
    /// <returns>Sixteen hexadecimal digits.</returns>
    public static string Fingerprint(WadSpriteSequence sequence)
    {
        var text = new StringBuilder();

        foreach (var sprite in sequence.Sprites)
            _ = text.Append(sprite.Texture.Hash.HashLow.ToString("x16", CultureInfo.InvariantCulture)).Append(sprite.Texture.Hash.HashHigh.ToString("x16", CultureInfo.InvariantCulture)).Append(';');

        return WadObjectEdits.Fingerprint(text.ToString());
    }

    /// <summary>Checks a fingerprint that a command was given.</summary>
    /// <param name="sequence">The sequence.</param>
    /// <param name="fingerprint">The fingerprint, or <see langword="null"/> when the command was given none.</param>
    /// <exception cref="InvalidOperationException">The sprites changed since the fingerprint was taken.</exception>
    public static void RequireFingerprint(WadSpriteSequence sequence, string? fingerprint)
    {
        if (fingerprint is not null && !string.Equals(fingerprint, Fingerprint(sequence), StringComparison.Ordinal))
            throw new InvalidOperationException("The sprites of the sequence " + sequence.Id.TypeId + " changed since they were listed: list them again with sprites.list.");
    }

    /// <summary>Makes a copy of a sequence with sprites added at the end, as Add of the sprite editor does.</summary>
    /// <param name="sequence">The sequence.</param>
    /// <param name="sprites">The new sprites.</param>
    /// <returns>The copy.</returns>
    public static WadSpriteSequence WithAdded(WadSpriteSequence sequence, IReadOnlyList<WadSprite> sprites)
    {
        var copy = sequence.Clone();

        copy.Sprites.AddRange(sprites);

        return copy;
    }

    /// <summary>Makes a copy of a sequence with one sprite in place of another, as Replace of the sprite editor does.</summary>
    /// <param name="sequence">The sequence.</param>
    /// <param name="index">The index of the sprite.</param>
    /// <param name="sprite">The new sprite.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ArgumentException">The sequence has no sprite with the index.</exception>
    public static WadSpriteSequence WithReplaced(WadSpriteSequence sequence, int index, WadSprite sprite)
    {
        RequireIndex(sequence, index);

        var copy = sequence.Clone();

        copy.Sprites[index] = sprite;

        return copy;
    }

    /// <summary>Makes a copy of a sequence with the alignment of some sprites recalculated, as Recalculate alignment of the sprite editor does for the selected sprite.</summary>
    /// <param name="sequence">The sequence.</param>
    /// <param name="indices">The indices of the sprites; an index named twice is aligned once.</param>
    /// <param name="alignment">The alignment.</param>
    /// <returns>The copy, or <see langword="null"/> when every sprite has that alignment already.</returns>
    /// <exception cref="ArgumentException">The sequence has no sprite with an index.</exception>
    public static WadSpriteSequence? WithAligned(WadSpriteSequence sequence, IReadOnlyCollection<int> indices, SpriteAlignment alignment)
    {
        foreach (int index in indices)
            RequireIndex(sequence, index);

        var copy = sequence.Clone();
        bool changed = false;

        foreach (int index in indices.Distinct())
        {
            var sprite = copy.Sprites[index];

            alignment.Apply(ref sprite);
            changed |= sprite.Alignment != sequence.Sprites[index].Alignment;
            copy.Sprites[index] = sprite;
        }

        return changed ? copy : null;
    }

    /// <summary>Makes a copy of a sequence without some sprites, as Delete of the sprite editor does.</summary>
    /// <param name="sequence">The sequence.</param>
    /// <param name="indices">The indices of the sprites; an index named twice is removed once.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ArgumentException">The sequence has no sprite with an index.</exception>
    public static WadSpriteSequence WithRemoved(WadSpriteSequence sequence, IReadOnlyCollection<int> indices)
    {
        foreach (int index in indices)
            RequireIndex(sequence, index);

        var removed = indices.ToHashSet();
        var copy = new WadSpriteSequence(sequence.Id);

        copy.Sprites.AddRange(sequence.Sprites.Where((_, index) => !removed.Contains(index)));

        return copy;
    }

    /// <summary>Checks an index of a sprite.</summary>
    /// <param name="sequence">The sequence.</param>
    /// <param name="index">The index.</param>
    /// <exception cref="ArgumentException">The sequence has no sprite with the index.</exception>
    public static void RequireIndex(WadSpriteSequence sequence, int index)
    {
        if (index < 0 || index >= sequence.Sprites.Count)
            throw new ArgumentException("The sequence has no sprite " + index + "; it has " + sequence.Sprites.Count + ".");
    }
}
