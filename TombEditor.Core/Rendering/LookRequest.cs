using System.Numerics;
using TombEditor.Navigation;
using TombLib;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Wad;

namespace TombEditor.Rendering;

/// <summary>What a look at the level draws: the level, its own camera, the size of the picture and what is drawn besides the rooms.</summary>
/// <param name="Level">The level.</param>
/// <param name="Camera">The camera of the look, which belongs to the look alone.</param>
/// <param name="Width">The width of the picture, in pixels.</param>
/// <param name="Height">The height of the picture, in pixels.</param>
/// <param name="Options">What is drawn besides the rooms, and how the rooms are shaded.</param>
public sealed record LookRequest(Level Level, LookCamera Camera, int Width, int Height, LookOptions Options)
{
    /// <summary>
    /// Gets the room that the look starts from: the rooms reached through its portals are drawn, its flip state decides whether flip rooms are drawn, and the sector overlays of the
    /// Geometry shading show in it. <see langword="null"/> draws every room of the level as it is with every flip map off.
    /// </summary>
    public Room? Room { get; init; }

    /// <summary>Gets the sectors of <see cref="Room"/> to outline as the selection of the editor is outlined, or <see langword="null"/> for none.</summary>
    public RectangleInt2? MarkedArea { get; init; }

    /// <summary>Gets the object to tint as the selected object of the editor is tinted, or <see langword="null"/> for none.</summary>
    public ObjectInstance? MarkedObject { get; init; }

    /// <summary>Gets where Lara stands in the picture to show the scale, without being part of the level, or <see langword="null"/> for a picture without her.</summary>
    public LookLara? Lara { get; init; }

    /// <summary>Gets the colors of the sectors and the overlays, as the editor shows them.</summary>
    public SectorColoringInfo Coloring { get; init; } = SectorColoringInfo.Default;

    /// <summary>Gets how many portals deep the rooms are drawn from <see cref="Room"/>, with <see cref="LookRoomScope.Portals"/>.</summary>
    public int PortalDepth { get; init; } = 6;

    /// <summary>Gets the width of the lines of the grid of the Geometry shading.</summary>
    public float GridLineWidth { get; init; } = 10.0f;

    /// <summary>Gets the resolution of the textures of objects.</summary>
    public ObjectTextureQuality ObjectQuality { get; init; } = ObjectTextureQuality.High;

    /// <summary>Gets whether the textures of the level are packed into a small atlas, as the safe mode of the editor does.</summary>
    public bool SafeMode { get; init; }

    /// <summary>Gets whether lights, cameras, sinks, sound sources and the other service objects are drawn as sprites, as the 3D view of the editor draws them by default, instead of meshes.</summary>
    public bool UseServiceSprites { get; init; } = true;

    /// <summary>Gets whether the edges are smoothed by multisampling.</summary>
    public bool Antialias { get; init; } = true;

    /// <summary>Gets the font of the labels of the rooms, in pixels.</summary>
    public float LabelPixelSize { get; init; } = 14.0f;

    /// <summary>
    /// Gets the color behind the rooms: the color of flip rooms when the look starts from a flip room, black behind the horizon when it is drawn and the wads of the level have one, and the
    /// background of the 3D view otherwise.
    /// </summary>
    public Vector4 Background
    {
        get
        {
            ColorScheme scheme = Coloring.SectorColorScheme;

            if (Room?.AlternateBaseRoom is not null)
                return scheme.ColorFlipRoom;

            return Options.Horizon && HasHorizon(Level) ? new Vector4(0.0f, 0.0f, 0.0f, 1.0f) : scheme.Color3DBackground;
        }
    }

    private static bool HasHorizon(Level level)
        => level.Settings.Engine.Wads.HorizonSlot is { } horizon && level.Settings.WadTryGetMoveable(new WadMoveableId(horizon)) is not null;
}
