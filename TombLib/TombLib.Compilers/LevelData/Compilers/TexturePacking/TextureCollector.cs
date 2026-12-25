#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// Collects the texture areas that the faces of a level show and gives each face the number of its texture info. Faces that show the same area share the info, also when they show it turned, and a face that
/// shows a frame of an animated texture set gets the info of that frame.
/// </summary>
/// <param name="rules">When two textures and two corners count as the same.</param>
/// <param name="animations">The animations that the faces can show.</param>
/// <param name="counter">Numbers the texture infos.</param>
internal sealed class TextureCollector(TexInfoLookupRules rules, TextureAnimations animations, TexInfoCounter counter)
{
    private readonly Dictionary<TextureDestination, TextureAreaCollection> _areas = [];

    /// <summary>Gets the texture info for what a face asks for.</summary>
    /// <param name="request">What the face asks for.</param>
    public FaceTexture Add(in TextureRequest request)
    {
        if (animations.Find(request) is { } frame)
            return frame;

        TextureAreaCollection areas = GetAreas(request.Destination);
        TextureMatch match;

        if (areas.Find(request) is { } existing)
        {
            match = existing;
        }
        else
        {
            match = areas.Add(request);
            match.Child.TexInfoIndex = counter.Take();
        }

        match.Parent.Use(request);
        return new FaceTexture(match.Child.TexInfoIndex, match.Rotation);
    }

    /// <summary>Gets the texture areas that belong to no animation.</summary>
    /// <param name="destination">The group of pages that the areas go to.</param>
    public TextureAreaCollection GetAreas(TextureDestination destination)
    {
        if (!_areas.TryGetValue(destination, out TextureAreaCollection? areas))
        {
            areas = new TextureAreaCollection(rules);
            _areas.Add(destination, areas);
        }

        return areas;
    }
}
