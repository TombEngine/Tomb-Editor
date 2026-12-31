using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Utils;

namespace TombEditor.Rendering;

/// <summary>
/// Room light above 1.0 as the engine of a level shows it (<see cref="LightRules.BrightRoomLight"/>). The room shader draws a texture with a light of up to 1.0 and adds a fixed share of what
/// is above it as gray, which is the way of no engine. So a face with such a light is drawn twice: once with its light up to 1.0, and once more on top to add the rest.
/// </summary>
/// <param name="settings">The settings of the level.</param>
internal readonly struct BrightRoomLight(LevelSettings settings)
{
    // What the shader adds of the light above 1.0.
    private const float ShaderShare = 0.37f;

    // TR4 adds (color - 128) / 2 of 255 to the texture, where 128 is the light 1.0.
    private const float AddedShare = 64.0f / 255.0f;

    private readonly LightRules _rules = settings.Engine.Lights;
    private readonly float _limitOfShader = GetLimitOfShader(settings.Engine);
    private readonly bool _isGray = settings.Engine.Lights.RoomLightDepth(settings) == LightColorDepth.Gray;

    /// <summary>
    /// Gives the light where the room shader cuts off the light of a level. An engine whose fog lowers the light cuts it off after the fog, so there the rooms keep all of their light up to the shader.
    /// </summary>
    /// <param name="engine">The engine of the level.</param>
    /// <returns>The brightest light that the engine shows, or 0 when <see cref="SplitForRoom"/> has cut off the light already.</returns>
    public static float GetLimitOfShader(EngineSpec engine)
        => engine.Fog.DistanceFormula == DistanceFogFormula.LowersLightByDepth ? engine.Lights.MaxRoomLight : 0.0f;

    // Whether the light that a second face adds is plain, without the texture of the face.
    private bool AddsPlainFaces
        => _rules.BrightRoomLight != BrightLight.BrightensTexture;

    /// <summary>Splits the light of a triangle into the part that its face draws and the part that a second face adds.</summary>
    /// <param name="light">The light of the three corners. It gets the light of the face itself.</param>
    /// <param name="blendMode">The blend mode of the texture.</param>
    /// <param name="isSeeThrough">Whether the texture has see-through pixels.</param>
    /// <returns>What the second face adds, or <see langword="null"/> when there is none.</returns>
    public AddedLight? Split(ref TriangleLight light, BlendMode blendMode, bool isSeeThrough)
    {
        // Without colored light only the brightness counts, which can be below 1.0 although a color is above it. The shader makes it of a light that stays as it is.
        TriangleLight shown = _isGray ? light.ToGray() : light;

        if (!shown.IsAboveOne)
            return null;

        shown = shown.AtMost(_rules.MaxRoomLight);
        light = shown.AtMost(1.0f);

        if (!shown.IsAboveOne)
            return null;

        TriangleLight rest = shown.AboveOne();

        // These modes take away from the background or mix with it, which a face that adds cannot continue.
        if (blendMode is BlendMode.Subtract or BlendMode.Exclude or BlendMode.Screen or BlendMode.Lighten)
            return null;

        if (!AddsPlainFaces)
            return new AddedLight(rest, IsPlain: false);

        if (!isSeeThrough)
            return new AddedLight(rest * AddedShare, IsPlain: true);

        // A plain face would fill the holes of the texture. The share of the shader keeps them, and is right where all three corners are above 1.0.
        light += rest * (AddedShare / ShaderShare);
        return null;
    }

    /// <summary>As <see cref="Split"/>, for a triangle of a room, of which the shader cuts off the light in some engines (<see cref="GetLimitOfShader"/>).</summary>
    /// <param name="light">The light of the three corners. It gets the light that the vertices of the face have.</param>
    /// <param name="blendMode">The blend mode of the texture.</param>
    /// <param name="isSeeThrough">Whether the texture has see-through pixels.</param>
    /// <returns>What the vertices of the second face have, or <see langword="null"/> when there is none.</returns>
    public AddedLight? SplitForRoom(ref TriangleLight light, BlendMode blendMode, bool isSeeThrough)
    {
        if (_limitOfShader <= 0.0f)
            return Split(ref light, blendMode, isSeeThrough);

        TriangleLight all = _isGray ? light.ToGray() : light;
        AddedLight? added = Split(ref light, blendMode, isSeeThrough);

        if (all.IsAboveOne)
            light = all;

        return added is null ? null : new AddedLight(all.AboveOne(), IsPlain: false);
    }

    /// <summary>The light of the three corners of a triangle.</summary>
    internal readonly record struct TriangleLight(Vector3 Corner0, Vector3 Corner1, Vector3 Corner2)
    {
        /// <summary>Gets a value indicating whether a corner has a color above 1.0.</summary>
        public bool IsAboveOne
            => IsAbove(Corner0) || IsAbove(Corner1) || IsAbove(Corner2);

        public static TriangleLight operator +(TriangleLight left, TriangleLight right)
            => new(left.Corner0 + right.Corner0, left.Corner1 + right.Corner1, left.Corner2 + right.Corner2);

        public static TriangleLight operator *(TriangleLight light, float factor)
            => new(light.Corner0 * factor, light.Corner1 * factor, light.Corner2 * factor);

        /// <summary>Gives the brightness of each corner as a gray.</summary>
        public TriangleLight ToGray()
            => new(ToGray(Corner0), ToGray(Corner1), ToGray(Corner2));

        /// <summary>Gives the light with no color above a limit.</summary>
        public TriangleLight AtMost(float limit)
            => new(Vector3.Min(Corner0, new Vector3(limit)), Vector3.Min(Corner1, new Vector3(limit)), Vector3.Min(Corner2, new Vector3(limit)));

        /// <summary>Gives what each color has above 1.0.</summary>
        public TriangleLight AboveOne()
            => new(AboveOne(Corner0), AboveOne(Corner1), AboveOne(Corner2));

        private static bool IsAbove(Vector3 light)
            => light.X > 1.0f || light.Y > 1.0f || light.Z > 1.0f;

        private static Vector3 AboveOne(Vector3 light)
            => Vector3.Max(light - Vector3.One, Vector3.Zero);

        // The weights of the shader.
        private static Vector3 ToGray(Vector3 light)
            => new(Vector3.Dot(light, new Vector3(0.2126f, 0.7152f, 0.0722f)));
    }

    /// <summary>The light that a second face adds to a face.</summary>
    /// <param name="Light">The light of its corners.</param>
    /// <param name="IsPlain">Whether it is added as it is, and not times the texture of the face.</param>
    internal readonly record struct AddedLight(TriangleLight Light, bool IsPlain);
}
