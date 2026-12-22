#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>The sprite sequences and sprite textures of a level as both compilers build them, each sprite texture in the format of its compiler.</summary>
/// <typeparam name="TTexture">The sprite texture of the compiler.</typeparam>
/// <param name="Sequences">One entry per sprite sequence: its object id, its sprite count and the offset of its first sprite.</param>
/// <param name="Textures">The sprite textures, in the order of the sequences.</param>
/// <param name="Pages">The pages or atlases the sprites are packed on.</param>
internal sealed record SpriteSequences<TTexture>(List<tr_sprite_sequence> Sequences, List<TTexture> Textures, List<ImageC> Pages)
{
    /// <summary>
    /// Packs every sprite of the sequences (each picture once) and builds the sequences and their textures. A sprite that cannot be packed (larger
    /// than a page, or with negative coordinates) gets no texture and a warning; its sequence still counts it.
    /// </summary>
    /// <param name="sequences">The sprite sequences of the level, in the order the file stores them.</param>
    /// <param name="allocator">The sprite allocator of the compiler.</param>
    /// <param name="progressReporter">Takes the warnings.</param>
    /// <param name="createTexture">Makes the texture of a sprite from where it was packed, given the pages.</param>
    public static SpriteSequences<TTexture> Build(IList<WadSpriteSequence> sequences, SpriteAllocator allocator, IProgressReporter progressReporter,
        Func<WadSprite, SpriteAllocator.Result, List<ImageC>, TTexture> createTexture)
    {
        var textureIds = new Dictionary<Hash, int>();

        foreach (var sprite in sequences.SelectMany(sequence => sequence.Sprites))
        {
            if (!textureIds.ContainsKey(sprite.Texture.Hash))
                textureIds.Add(sprite.Texture.Hash, allocator.GetOrAllocateTextureID(sprite.Texture));
        }

        List<ImageC> pages = allocator.PackTextures();

        var tempSequences = new List<tr_sprite_sequence>();
        var tempSprites = new List<TTexture>();
        var lastOffset = 0;

        foreach (var sequence in sequences)
        {
            var newSequence = new tr_sprite_sequence
            {
                NegativeLength = (short)-sequence.Sprites.Count,
                ObjectID = (int)sequence.Id.TypeId,
                Offset = (short)lastOffset
            };

            foreach (var sprite in sequence.Sprites)
            {
                var id = textureIds[sprite.Texture.Hash];
                if (id == -1)
                {
                    progressReporter.ReportWarn("Sprite #" + sequence.Sprites.IndexOf(sprite) +
                        " in sequence #" + sequence.Id.TypeId + " wasn't added: size is too big or coordinates are invalid.");
                    continue;
                }

                tempSprites.Add(createTexture(sprite, allocator.GetPackInfo(id), pages));
            }

            tempSequences.Add(newSequence);
            lastOffset += sequence.Sprites.Count;
        }

        return new SpriteSequences<TTexture>(tempSequences, tempSprites, pages);
    }
}
