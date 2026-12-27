#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// The parent areas of a collection in the order in which they were added, which a face can also look up by its texture and by the top left corner of what it shows. A level has thousands of parent
/// areas and many more faces, so no face can go through all of them.
/// </summary>
/// <param name="rules">When two textures count as the same.</param>
internal sealed class ParentAreaIndex(TexInfoLookupRules rules)
{
    private static readonly IReadOnlyList<ParentTextureArea> s_none = [];

    private readonly List<ParentTextureArea> _all = [];

    // By the texture object, because the comparison of two different objects takes long and is needed only once for each two of them.
    private readonly Dictionary<Texture, TextureEntry> _entries = new(ReferenceEqualityComparer.Instance);

    // Two textures count as the same only when they have the same hash code or the same path, so only those are compared. A wad can have thousands of textures.
    private readonly Dictionary<int, List<Texture>> _byHashCode = [];
    private readonly Dictionary<string, List<Texture>> _byPath = new(StringComparer.OrdinalIgnoreCase);

    private int _nextOrder;

    /// <summary>Gets all parent areas.</summary>
    public IReadOnlyList<ParentTextureArea> All
        => _all;

    /// <summary>Gets the parent areas whose texture shows the same picture as a texture.</summary>
    /// <param name="texture">The texture.</param>
    public IReadOnlyList<ParentTextureArea> GetAreas(Texture texture)
        => GetEntry(texture).Areas;

    /// <summary>Gets the parent areas whose texture shows the same picture as a texture, and which have a child at a corner.</summary>
    /// <param name="texture">The texture.</param>
    /// <param name="corner">The corner, from <see cref="ParentTextureArea.GetCorner"/>.</param>
    public IReadOnlyList<ParentTextureArea> GetAreasAt(Texture texture, (int X, int Y) corner)
        => GetEntry(texture).AreasByCorner.TryGetValue(corner, out List<ParentTextureArea>? areas) ? areas : s_none;

    /// <summary>Adds a parent area behind the others.</summary>
    /// <param name="parent">The parent area.</param>
    public void Add(ParentTextureArea parent)
    {
        parent.Order = _nextOrder++;
        TextureEntry entry = GetEntry(parent.Texture);
        _all.Add(parent);

        foreach (TextureEntry same in entry.Same)
            same.Add(parent);
    }

    /// <summary>Removes a parent area.</summary>
    /// <param name="parent">The parent area.</param>
    public void Remove(ParentTextureArea parent)
    {
        _all.Remove(parent);

        foreach (TextureEntry same in GetEntry(parent.Texture).Same)
            same.Remove(parent);
    }

    /// <summary>Notes that a parent area of the index got a child.</summary>
    /// <param name="parent">The parent area.</param>
    /// <param name="corner">The corner of the child.</param>
    public void AddCorner(ParentTextureArea parent, (int X, int Y) corner)
    {
        foreach (TextureEntry same in GetEntry(parent.Texture).Same)
            same.AddCorner(parent, corner);
    }

    private TextureEntry GetEntry(Texture texture)
    {
        if (_entries.TryGetValue(texture, out TextureEntry? entry))
            return entry;

        entry = new TextureEntry();
        Connect(entry, texture, _byHashCode, texture.GetHashCode());

        if (!string.IsNullOrEmpty(texture.AbsolutePath))
            Connect(entry, texture, _byPath, texture.AbsolutePath);

        if (entry.Same.Count > 0)
        {
            foreach (ParentTextureArea parent in _all.Where(parent => entry.Same.Contains(_entries[parent.Texture])))
                entry.Add(parent);
        }

        entry.Same.Add(entry);
        _entries.Add(texture, entry);
        return entry;
    }

    // Connects a new entry with those of the same textures among the ones with the same key.
    private void Connect<TKey>(TextureEntry entry, Texture texture, Dictionary<TKey, List<Texture>> texturesByKey, TKey key) where TKey : notnull
    {
        if (!texturesByKey.TryGetValue(key, out List<Texture>? others))
            texturesByKey.Add(key, others = []);

        foreach (Texture other in others)
        {
            if (!rules.IsSameTexture(texture, other))
                continue;

            entry.Same.Add(_entries[other]);
            _entries[other].Same.Add(entry);
        }

        others.Add(texture);
    }

    // What a face with one texture can find.
    private sealed class TextureEntry
    {
        // The entries of the textures that show the same picture, this one too. Two of them need not show the same picture as each other (see TombEngineTexInfoLookupRules).
        public HashSet<TextureEntry> Same { get; } = [];

        public List<ParentTextureArea> Areas { get; } = [];

        public Dictionary<(int X, int Y), List<ParentTextureArea>> AreasByCorner { get; } = [];

        public void Add(ParentTextureArea parent)
        {
            Areas.Add(parent);

            foreach ((int X, int Y) corner in parent.Corners)
                AddCorner(parent, corner);
        }

        public void Remove(ParentTextureArea parent)
        {
            Areas.Remove(parent);

            foreach ((int X, int Y) corner in parent.Corners)
                AreasByCorner[corner].Remove(parent);
        }

        public void AddCorner(ParentTextureArea parent, (int X, int Y) corner)
        {
            if (!AreasByCorner.TryGetValue(corner, out List<ParentTextureArea>? areas))
            {
                areas = [];
                AreasByCorner.Add(corner, areas);
            }

            // An older parent area can get a child after a newer one, and the older one still comes first.
            int place = areas.Count;

            while (place > 0 && areas[place - 1].Order > parent.Order)
                place--;

            if (place == 0 || areas[place - 1] != parent)
                areas.Insert(place, parent);
        }
    }
}
