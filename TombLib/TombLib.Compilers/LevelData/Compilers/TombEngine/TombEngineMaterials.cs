#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TombEngine;

/// <summary>
/// Loads the material maps of the textures of a level, each one once. The rooms, the objects and each animation have atlases of their own that can show the same texture, and the maps are large pictures.
/// They are kept only until the last of these groups is drawn.
/// </summary>
internal sealed class TombEngineMaterials
{
    private readonly LevelSettings _settings;

    // By the texture object: two textures with equal pixels can have different materials.
    private readonly Dictionary<Texture, TombEngineMaterialMaps> _maps = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<Texture, int> _groupsLeft = new(ReferenceEqualityComparer.Instance);

    /// <summary>Initializes a new instance of the <see cref="TombEngineMaterials"/> class, without any maps.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="groups">The groups of areas that will be drawn.</param>
    public TombEngineMaterials(LevelSettings settings, IEnumerable<IReadOnlyList<ParentTextureArea>> groups)
    {
        _settings = settings;

        foreach (Texture texture in groups.SelectMany(TexturesOf))
            _groupsLeft[texture] = _groupsLeft.GetValueOrDefault(texture) + 1;
    }

    /// <summary>Gets the maps of a texture.</summary>
    /// <param name="texture">The texture.</param>
    public TombEngineMaterialMaps GetMaps(Texture texture)
    {
        if (!_maps.TryGetValue(texture, out TombEngineMaterialMaps? maps))
        {
            maps = TombEngineMaterialMaps.Load(texture, _settings);
            _maps.Add(texture, maps);
        }

        return maps;
    }

    /// <summary>Forgets the maps that no group after this one shows.</summary>
    /// <param name="group">The group, which is drawn.</param>
    public void FinishGroup(IReadOnlyList<ParentTextureArea> group)
    {
        foreach (Texture texture in TexturesOf(group))
        {
            if (--_groupsLeft[texture] == 0)
                _maps.Remove(texture);
        }
    }

    private static IEnumerable<Texture> TexturesOf(IReadOnlyList<ParentTextureArea> group)
        => group.Select(static area => area.Texture).Distinct<Texture>(ReferenceEqualityComparer.Instance);
}
