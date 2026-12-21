#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Util;

/// <summary>
/// Collects the sprite pictures of a level, each once, and packs them into the sprite pages of an engine. Pictures with the same hash count as one;
/// the largest come first, so they find room before the small ones fill it. How the pages are laid out is the point where the engines differ: see
/// <see cref="SpritePackingRules"/>.
/// </summary>
internal sealed class SpriteAllocator
{
    private readonly SpritePackingRules _rules;
    private readonly List<TextureView> _usedTextures = [];
    private readonly Dictionary<TextureView, int> _usedTexturesLookup = new();
    private readonly Dictionary<Hash, Texture> _hashedTextures = new();
    private Result[] _usedTexturePackInfos = [];

    /// <summary>Starts an allocator with no sprites.</summary>
    /// <param name="rules">How the engine lays out its sprite pages.</param>
    public SpriteAllocator(SpritePackingRules rules)
        => _rules = rules;

    /// <summary>An area of a texture that holds one sprite.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct TextureView : IEquatable<TextureView>
    {
        public Texture Texture;
        public RectangleInt2 Area;

        public TextureView(Texture texture, RectangleInt2 area)
        {
            Texture = texture;
            Area = area;
        }

        public static implicit operator TextureView(Texture texture)
            => new(texture, new RectangleInt2(new VectorInt2(), texture.Image.Size));

        // The default equality of a struct compares by reflection, which is far too slow for the lookups.
        public static bool operator ==(TextureView first, TextureView second)
            => first.Texture == second.Texture && first.Area == second.Area;

        public static bool operator !=(TextureView first, TextureView second)
            => !(first == second);

        public readonly bool Equals(TextureView other)
            => this == other;

        public override readonly bool Equals(object? other)
            => other is TextureView view && this == view;

        public override readonly int GetHashCode()
            => Texture.GetHashCode();
    }

    /// <summary>Where a sprite was placed.</summary>
    public struct Result
    {
        /// <summary>The page or atlas of the sprite.</summary>
        public ushort OutputTextureID;

        /// <summary>The top left corner of the sprite on its page; for an engine that pads its sprites, the corner of the padding.</summary>
        public VectorInt2 Pos;
    }

    /// <summary>Adds a sprite, or finds it when it was added before.</summary>
    /// <param name="texture">The sprite.</param>
    /// <returns>The id of the sprite, or <c>-1</c> when it is larger than a page or has negative coordinates.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The area of the sprite is not inside its picture.</exception>
    public int GetOrAllocateTextureID(TextureView texture)
    {
        if (!new Rectangle2(new Vector2(), texture.Texture.Image.Size).Contains(texture.Area))
            throw new ArgumentOutOfRangeException(nameof(texture), "The area of a sprite is not inside its picture.");

        if (texture.Area.X0 < 0 || texture.Area.Y0 < 0 || texture.Area.X1 < 0 || texture.Area.Y1 < 0)
            return -1;

        if (texture.Area.Width > _rules.MaxSpriteSize || texture.Area.Height > _rules.MaxSpriteSize)
            return -1;

        if (texture.Texture is TextureHashed textureHashed)
        {
            if (_hashedTextures.TryGetValue(textureHashed.Hash, out Texture? existingTexture))
                texture.Texture = existingTexture;
            else
                _hashedTextures.Add(textureHashed.Hash, texture.Texture);
        }

        if (_usedTexturesLookup.TryGetValue(texture, out int textureID))
            return textureID;

        textureID = _usedTextures.Count;
        _usedTextures.Add(texture);
        _usedTexturesLookup.Add(texture, textureID);
        return textureID;
    }

    /// <summary>Packs the sprites into the pages of the engine.</summary>
    /// <returns>The pages.</returns>
    public List<ImageC> PackTextures()
    {
        int[] packingOrder = new int[_usedTextures.Count];

        for (int i = 0; i < _usedTextures.Count; ++i)
            packingOrder[i] = i;

        Array.Sort(packingOrder, new PackingOrder(_usedTextures));

        _usedTexturePackInfos = new Result[_usedTextures.Count];
        return _rules.Pack(_usedTextures, packingOrder, _usedTexturePackInfos);
    }

    /// <summary>Gets where a sprite was placed by <see cref="PackTextures"/>.</summary>
    /// <param name="id">The id of the sprite.</param>
    public Result GetPackInfo(int id)
        => _usedTexturePackInfos[id];

    // The tallest sprites first, counting the longer side as the height because a sprite could be turned, then the largest.
    private sealed class PackingOrder(List<TextureView> textures) : IComparer<int>
    {
        public int Compare(int firstIndex, int secondIndex)
        {
            TextureView first = textures[firstIndex];
            TextureView second = textures[secondIndex];

            int firstMaxHeight = Math.Max(first.Area.Width, first.Area.Height);
            int secondMaxHeight = Math.Max(second.Area.Width, second.Area.Height);

            if (firstMaxHeight != secondMaxHeight)
                return firstMaxHeight > secondMaxHeight ? -1 : 1;

            int firstArea = first.Area.Width * first.Area.Height;
            int secondArea = second.Area.Width * second.Area.Height;

            if (firstArea != secondArea)
                return firstArea > secondArea ? -1 : 1;

            return 0;
        }
    }
}
