namespace TombEditor.Rendering;

/// <summary>How a look shades the faces of the rooms.</summary>
public enum LookShading
{
    /// <summary>The colors of the sectors (floor, wall, trigger, portal and the other kinds) with the grid, as the Geometry mode of the editor draws them.</summary>
    Geometry,

    /// <summary>The textures at full brightness, as the Face edit mode of the editor draws them.</summary>
    Textured,

    /// <summary>The textures with the lighting of the rooms, as the Lighting mode of the editor draws them.</summary>
    Lit
}

/// <summary>Which rooms a look draws.</summary>
public enum LookRoomScope
{
    /// <summary>Only the room that the look starts from.</summary>
    Room,

    /// <summary>The room that the look starts from and the rooms reached from it through portals, as the editor draws them with "Draw portals" on.</summary>
    Portals,

    /// <summary>Every room of the level.</summary>
    All
}

/// <summary>What a look draws besides the rooms.</summary>
/// <param name="Shading">How the faces of the rooms are shaded.</param>
/// <param name="Rooms">Which rooms are drawn.</param>
/// <param name="Moveables">Whether moveables (Lara, enemies, pickups, doors) are drawn.</param>
/// <param name="Statics">Whether static meshes are drawn.</param>
/// <param name="ImportedGeometry">Whether imported geometry is drawn.</param>
/// <param name="Markers">Whether the markers of the objects that the game does not draw as meshes are drawn: lights, cameras, flyby cameras, sinks, sound sources and the like, the room sprites, and in the texture views the grid outlines of invisible faces.</param>
/// <param name="GhostBlocks">Whether ghost blocks are drawn.</param>
/// <param name="Volumes">Whether trigger volumes are drawn.</param>
/// <param name="Horizon">Whether the horizon (the sky) is drawn behind the rooms, when the level has one.</param>
/// <param name="RoomLabels">Whether the slot and the name of every drawn room are written at its middle.</param>
public sealed record LookOptions(
    LookShading Shading = LookShading.Textured,
    LookRoomScope Rooms = LookRoomScope.Portals,
    bool Moveables = true,
    bool Statics = true,
    bool ImportedGeometry = true,
    bool Markers = true,
    bool GhostBlocks = false,
    bool Volumes = false,
    bool Horizon = true,
    bool RoomLabels = false);
