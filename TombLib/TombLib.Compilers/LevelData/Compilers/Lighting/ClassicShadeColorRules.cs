#nullable enable

using System.Numerics;
using TombLib.LevelData.LevelOptions;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>
/// The shade matching rules of the classic compiler, by game version: TR5 keeps a 32-bit color in each vertex, TRNG with 32-bit room lighting a
/// 24-bit color split over the two light words, and every other version one light word, written to both (a 15-bit color from TR3 on, a grayscale in
/// TR1 and TR2, which blend it as a grayscale).
/// </summary>
internal sealed class ClassicShadeColorRules : ShadeColorRules<uint>
{
    // A grayscale counts down: zero is the brightest, twice the normal brightness.
    private const int Darkest = 255 << 5;

    private readonly VertexColorFormat _format;
    private readonly bool _grayscale;

    private ClassicShadeColorRules(VertexColorFormat format, bool grayscale)
    {
        _format = format;
        _grayscale = grayscale;
    }

    private enum VertexColorFormat
    {
        LightWord,
        NgLighting24,
        Color32
    }

    /// <summary>Gets the rules for the game version and room lighting of the level.</summary>
    public static ClassicShadeColorRules For(LevelSettings settings)
    {
        VertexColorFormat format;

        if (ClassicFileFormat.Of(settings.GameVersion).HasColorInRoomVertices)
            format = VertexColorFormat.Color32;
        else if (settings.Room32BitLighting && settings.Engine.Options.IsUsed(LevelOption.Room32BitLighting))
            format = VertexColorFormat.NgLighting24;
        else
            format = VertexColorFormat.LightWord;

        return new ClassicShadeColorRules(format, !settings.Engine.Lights.HasColor);
    }

    /// <summary>Reads the color of a compiled vertex.</summary>
    public uint Read(tr_room_vertex vertex) => _format switch
    {
        VertexColorFormat.Color32 => vertex.Color,
        VertexColorFormat.NgLighting24 => UnpackFrom24BitPair(vertex.Lighting1, vertex.Lighting2),
        _ => vertex.Lighting2
    };

    /// <summary>Gives a compiled vertex a color that <see cref="Read"/> or <see cref="Blend"/> made.</summary>
    public tr_room_vertex Write(tr_room_vertex vertex, uint color)
    {
        switch (_format)
        {
            case VertexColorFormat.Color32:
                vertex.Color = color;
                break;

            case VertexColorFormat.NgLighting24:
                vertex.Lighting1 = PackTo24BitLow(color);
                vertex.Lighting2 = PackTo24BitHigh(color);
                break;

            default:
                vertex.Lighting1 = (ushort)color;
                vertex.Lighting2 = (ushort)color;
                break;
        }

        return vertex;
    }

    public override Vector3 ToLight(uint color)
    {
        if (_grayscale)
            return new Vector3((Darkest - color) / (Darkest / 2.0f));

        if (_format == VertexColorFormat.LightWord)
            return new Vector3((color >> 10) & 0x1f, (color >> 5) & 0x1f, color & 0x1f) / 16.0f;

        return new Vector3((color >> 16) & 0xff, (color >> 8) & 0xff, color & 0xff) / 128.0f;
    }

    public override uint FromLight(Vector3 light)
    {
        // The colors that were blended are finer than the 8 bits of a grayscale, and so are those between them.
        if (_grayscale)
            return Darkest - ToWhole(light.GetLuma() * (Darkest / 2.0f), Darkest);

        if (_format == VertexColorFormat.LightWord)
            return (ToWhole(light.X * 16.0f, 0x1f) << 10) | (ToWhole(light.Y * 16.0f, 0x1f) << 5) | ToWhole(light.Z * 16.0f, 0x1f);

        return 0xff000000 | (ToWhole(light.X * 128.0f, 0xff) << 16) | (ToWhole(light.Y * 128.0f, 0xff) << 8) | ToWhole(light.Z * 128.0f, 0xff);

        static uint ToWhole(float value, int highest)
            => (uint)float.Clamp(value + 0.5f, 0.0f, highest);
    }

    public override uint Blend(uint otherColor, uint reference)
    {
        if (_grayscale)
        {
            ushort lighting = (ushort)otherColor;
            return (ushort)(Darkest - (((Darkest - lighting) / 2) + ((Darkest - reference) / 2)));
        }

        if (_format == VertexColorFormat.LightWord)
        {
            ushort lighting = (ushort)otherColor;
            return (ushort)((((lighting & 0x1f) + (reference & 0x1f)) >> 1) |
                            32 * (((((lighting >> 5) & 0x1f) + ((reference >> 5) & 0x1f)) >> 1) |
                                32 * ((((lighting >> 10) & 0x1f) + ((reference >> 10) & 0x1f)) >> 1)));
        }

        return (uint)(0xff000000 | (((((otherColor & 0xff) + (reference & 0xff)) >> 1) |
                            256 * (((((otherColor >> 8) & 0xff) + ((reference >> 8) & 0xff)) >> 1) |
                                256 * ((((otherColor >> 16) & 0xff) + ((reference >> 16) & 0xff)) >> 1)))));
    }

    private static uint UnpackFrom24BitPair(ushort packed1, ushort packed2)
        => (uint)(((packed1 & 0x1c0) << 10) | ((packed2 & 0x7c00) << 9) | ((packed1 & 0x38) << 5) | ((packed2 & 0x3e0) << 6) | (packed1 & 0x7) | ((packed2 & 0x1f) << 3));

    private static ushort PackTo24BitHigh(uint packed)
        => (ushort)(((packed & 0xf80000) >> 9) | ((packed & 0xf800) >> 6) | ((packed & 0xf8) >> 3));

    private static ushort PackTo24BitLow(uint packed)
        => (ushort)(((packed & 0x70000) >> 10) | ((packed & 0x700) >> 5) | (packed & 0x7));
}
