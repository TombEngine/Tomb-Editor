using System.Collections.Generic;
using System.Linq;
using TombLib.Rendering;
using TombLib.Workbench.Settings;
using static TombEditor.Settings.SettingFactory;

namespace TombEditor.Settings;

/// <summary>
/// The theme colours of Tomb Editor: the color theme of the window and the colors that the 3D view, the 2D map and the sector grid draw with, which no theme changes, and the look of the 2D map around its rooms.
/// </summary>
/// <remarks>
/// The colors default to <see cref="ColorScheme.Default"/>. Each is stored as text (<see cref="ColorText"/>); <see cref="ViewColors"/> names the field of the
/// <see cref="ColorScheme"/> that each one fills.
/// </remarks>
public static class ThemeSettings
{
    private const string Theme = "Theme/Window";
    private const string View = "Theme/ViewColors";

    /// <summary>
    /// Gets the id of the color theme of the window (<c>darkui.dark</c>, a bundled theme or a file of the user themes folder); empty while none was chosen, which is Dark.
    /// </summary>
    public static SettingDescriptor<string> ColorTheme { get; } = Text(
        "theme.colorTheme", Theme, string.Empty,
        "Color theme", "The id of the color theme of the window. Empty is the built-in Dark theme.");

    public static SettingDescriptor<string> Selection { get; } = Color(
        "viewColors.selection", View, ColorText.Format(ColorScheme.Default.ColorSelection),
        "Selection", "The outline of the selected sectors and objects.");

    public static SettingDescriptor<string> Background3D { get; } = Color(
        "viewColors.background3D", View, ColorText.Format(ColorScheme.Default.Color3DBackground),
        "3D background", "The background of the 3D view.");

    public static SettingDescriptor<string> Background2D { get; } = Color(
        "viewColors.background2D", View, ColorText.Format(ColorScheme.Default.Color2DBackground),
        "2D background", "The background of the 2D map and of the sector grids. While it has its default, a map that matches the theme has the background of the theme.");

    public static SettingDescriptor<string> FlipRoom { get; } = Color(
        "viewColors.flipRoom", View, ColorText.Format(ColorScheme.Default.ColorFlipRoom),
        "Flipped room background", "The background of the 2D map behind a room of a flip map.");

    public static SettingDescriptor<string> Portal { get; } = Color(
        "viewColors.portal", View, ColorText.Format(ColorScheme.Default.ColorPortal),
        "2D portal highlight", "The portals on the 2D map and in the sector grid.");

    public static SettingDescriptor<string> PortalEffect { get; } = Color(
        "viewColors.portalEffect", View, ColorText.Format(ColorScheme.Default.ColorPortalEffect),
        "2D portal effect highlight", "The portals that carry an effect, on the 2D map and in the sector grid.");

    public static SettingDescriptor<string> PortalFace { get; } = Color(
        "viewColors.portalFace", View, ColorText.Format(ColorScheme.Default.ColorPortalFace),
        "3D portal face highlight", "The faces of the portals in the 3D view.");

    public static SettingDescriptor<string> Floor { get; } = Color(
        "viewColors.floor", View, ColorText.Format(ColorScheme.Default.ColorFloor),
        "Floor", "The floor sectors in the sector grid and in the sector coloring of the 3D view.");

    public static SettingDescriptor<string> BorderWall { get; } = Color(
        "viewColors.borderWall", View, ColorText.Format(ColorScheme.Default.ColorBorderWall),
        "Border wall", "The border walls in the sector grid.");

    public static SettingDescriptor<string> Wall { get; } = Color(
        "viewColors.wall", View, ColorText.Format(ColorScheme.Default.ColorWall),
        "Center wall section", "The middle part of a wall.");

    public static SettingDescriptor<string> WallLower { get; } = Color(
        "viewColors.wallLower", View, ColorText.Format(ColorScheme.Default.ColorWallLower),
        "Lower wall section", "The lower part of a wall, below a floor step.");

    public static SettingDescriptor<string> WallUpper { get; } = Color(
        "viewColors.wallUpper", View, ColorText.Format(ColorScheme.Default.ColorWallUpper),
        "Upper wall section", "The upper part of a wall, above a ceiling step.");

    public static SettingDescriptor<string> Trigger { get; } = Color(
        "viewColors.trigger", View, ColorText.Format(ColorScheme.Default.ColorTrigger),
        "Trigger", "The sectors that hold a trigger.");

    public static SettingDescriptor<string> Monkey { get; } = Color(
        "viewColors.monkey", View, ColorText.Format(ColorScheme.Default.ColorMonkey),
        "Monkeyswing", "The sectors that Lara can monkeyswing under.");

    public static SettingDescriptor<string> Climb { get; } = Color(
        "viewColors.climb", View, ColorText.Format(ColorScheme.Default.ColorClimb),
        "Climb", "The climbable walls.");

    public static SettingDescriptor<string> Box { get; } = Color(
        "viewColors.box", View, ColorText.Format(ColorScheme.Default.ColorBox),
        "Box", "The sectors that are marked as boxes for the enemies.");

    public static SettingDescriptor<string> Death { get; } = Color(
        "viewColors.death", View, ColorText.Format(ColorScheme.Default.ColorDeath),
        "Death", "The sectors that kill Lara.");

    public static SettingDescriptor<string> NotWalkable { get; } = Color(
        "viewColors.notWalkable", View, ColorText.Format(ColorScheme.Default.ColorNotWalkable),
        "Not walkable", "The sectors that enemies do not walk on.");

    public static SettingDescriptor<string> Beetle { get; } = Color(
        "viewColors.beetle", View, ColorText.Format(ColorScheme.Default.ColorBeetle),
        "Beetle mark", "The beetle checkpoints (the right minecart turns of TR3).");

    public static SettingDescriptor<string> TriggerTriggerer { get; } = Color(
        "viewColors.triggerTriggerer", View, ColorText.Format(ColorScheme.Default.ColorTriggerTriggerer),
        "Trigger triggerer mark", "The trigger triggerers (the left minecart turns of TR3).");

    public static SettingDescriptor<string> ForceSolidFloor { get; } = Color(
        "viewColors.forceSolidFloor", View, ColorText.Format(ColorScheme.Default.ColorForceSolidFloor),
        "Force solid floor", "The sectors whose floor is solid although a portal lies below.");

    public static SettingDescriptor<string> IllegalSlope { get; } = Color(
        "viewColors.illegalSlope", View, ColorText.Format(ColorScheme.Default.ColorIllegalSlope),
        "Illegal slope", "The slopes that Lara cannot stand on and the engine does not handle.");

    public static SettingDescriptor<string> SeamCrack { get; } = Color(
        "viewColors.seamCrack", View, ColorText.Format(ColorScheme.Default.ColorSeamCrack),
        "Seam crack", "The cracks between faces that do not meet.");

    public static SettingDescriptor<string> SlideDirection { get; } = Color(
        "viewColors.slideDirection", View, ColorText.Format(ColorScheme.Default.ColorSlideDirection),
        "Slide direction", "The arrows of the direction that a slope slides Lara to.");

    public static SettingDescriptor<string> EnemyReach { get; } = Color(
        "viewColors.enemyReach", View, ColorText.Format(ColorScheme.Default.ColorEnemyReach),
        "Enemy reach", "The floor that the selected enemy can get to.");

    public static SettingDescriptor<string> EnemyReachBox { get; } = Color(
        "viewColors.enemyReachBox", View, ColorText.Format(ColorScheme.Default.ColorEnemyReachBox),
        "Enemy reach - Box sectors", "The sectors with the Box flag that the selected enemy can get to while nothing blocks them.");

    public static SettingDescriptor<string> DirectionMark { get; } = Color(
        "viewColors.directionMark", View, ColorText.Format(ColorScheme.Default.ColorDirectionMark),
        "Direction marks", "The marks that show how doors and trapdoors open and where balls roll to.");

    public static SettingDescriptor<string> RoomsAbove2D { get; } = Color(
        "viewColors.roomsAbove2D", View, ColorText.Format(ColorScheme.Default.Color2DRoomsAbove),
        "2D map - rooms above current", "The rooms above the current room on the 2D map.");

    public static SettingDescriptor<string> RoomsBelow2D { get; } = Color(
        "viewColors.roomsBelow2D", View, ColorText.Format(ColorScheme.Default.Color2DRoomsBelow),
        "2D map - rooms below current", "The rooms below the current room on the 2D map.");

    public static SettingDescriptor<string> RoomsMoved2D { get; } = Color(
        "viewColors.roomsMoved2D", View, ColorText.Format(ColorScheme.Default.Color2DRoomsMoved),
        "2D map - moved rooms", "The rooms that are being moved on the 2D map.");

    /// <summary>
    /// Gets where the 2D map takes its sheet, its lines and its texts from. The rooms have the colors of the view either way.
    /// </summary>
    public static SettingDescriptor<Map2DColors> Map2D { get; } = Choice(
        "viewColors.map2D", View, Map2DColors.MatchTheme,
        "2D map colors", "Whether the 2D map matches the color theme of the window or keeps its classic light colors. A 2D background of your own is used either way.");

    /// <summary>
    /// Gets each color of the view with the field of <see cref="ColorScheme"/> that it fills, in the order of the Options window.
    /// </summary>
    public static IReadOnlyList<ViewColor> ViewColors { get; } =
    [
        new(Selection, nameof(ColorScheme.ColorSelection)),
        new(Background3D, nameof(ColorScheme.Color3DBackground)),
        new(Background2D, nameof(ColorScheme.Color2DBackground)),
        new(FlipRoom, nameof(ColorScheme.ColorFlipRoom)),
        new(Portal, nameof(ColorScheme.ColorPortal)),
        new(PortalEffect, nameof(ColorScheme.ColorPortalEffect)),
        new(PortalFace, nameof(ColorScheme.ColorPortalFace)),
        new(Floor, nameof(ColorScheme.ColorFloor)),
        new(BorderWall, nameof(ColorScheme.ColorBorderWall)),
        new(Wall, nameof(ColorScheme.ColorWall)),
        new(WallLower, nameof(ColorScheme.ColorWallLower)),
        new(WallUpper, nameof(ColorScheme.ColorWallUpper)),
        new(Trigger, nameof(ColorScheme.ColorTrigger)),
        new(Monkey, nameof(ColorScheme.ColorMonkey)),
        new(Climb, nameof(ColorScheme.ColorClimb)),
        new(Box, nameof(ColorScheme.ColorBox)),
        new(Death, nameof(ColorScheme.ColorDeath)),
        new(NotWalkable, nameof(ColorScheme.ColorNotWalkable)),
        new(Beetle, nameof(ColorScheme.ColorBeetle)),
        new(TriggerTriggerer, nameof(ColorScheme.ColorTriggerTriggerer)),
        new(ForceSolidFloor, nameof(ColorScheme.ColorForceSolidFloor)),
        new(IllegalSlope, nameof(ColorScheme.ColorIllegalSlope)),
        new(SeamCrack, nameof(ColorScheme.ColorSeamCrack)),
        new(SlideDirection, nameof(ColorScheme.ColorSlideDirection)),
        new(EnemyReach, nameof(ColorScheme.ColorEnemyReach)),
        new(EnemyReachBox, nameof(ColorScheme.ColorEnemyReachBox)),
        new(DirectionMark, nameof(ColorScheme.ColorDirectionMark)),
        new(RoomsAbove2D, nameof(ColorScheme.Color2DRoomsAbove)),
        new(RoomsBelow2D, nameof(ColorScheme.Color2DRoomsBelow)),
        new(RoomsMoved2D, nameof(ColorScheme.Color2DRoomsMoved))
    ];

    /// <summary>
    /// Gets every theme setting: the color theme, the colors of the view, then the look of the 2D map.
    /// </summary>
    public static IReadOnlyList<SettingDescriptor> All { get; } = [ColorTheme, .. ViewColors.Select(static color => color.Descriptor), Map2D];
}

/// <summary>
/// A color of the view and the field of <see cref="ColorScheme"/> that holds it while the editor runs.
/// </summary>
/// <param name="Descriptor">The setting.</param>
/// <param name="FieldName">The name of the <see cref="System.Numerics.Vector4"/> field of <see cref="ColorScheme"/>.</param>
public sealed record ViewColor(SettingDescriptor<string> Descriptor, string FieldName);
