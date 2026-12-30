#nullable enable

using System;
using System.Collections.Generic;

namespace TombEditor.Commands;

/// <summary>
/// The icon of each command that has one. The main menu, the toolbar and the command palette read it here, so a command has the same icon everywhere.
/// </summary>
/// <remarks>
/// An icon stands here when a menu item or a button that runs exactly this command shows it, or the list of light types in the lighting panel shows it for the light that the command adds. A command without a picture of its own is left out and shows none.
/// The icon is the one of the resting state: a button may show another while the state of the editor changes what it does (<see cref="InteractiveCommandStates.GetToolbarIconKey"/>).
/// </remarks>
internal static class CommandIcons
{
    /// <summary>Gets the path of each icon in <c>TombLib.Icons</c>, by the id of the command.</summary>
    public static IReadOnlyDictionary<string, string> All { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // Files and building
        ["NewLevel"] = "General/create_new",
        ["OpenLevel"] = "General/folder",
        ["SaveLevel"] = "General/Save",
        ["SaveLevelAs"] = "General/Save_As",
        ["ImportPrj"] = "General/Import",
        ["ConvertLevelToTombEngine"] = "Actions/TEN",
        ["BuildAndPlay"] = "Actions/play",
        ["BuildAndPlayPreview"] = "Actions/play_fast",
        ["BuildLevel"] = "Actions/compile",
        ["CheckLevel"] = "General/Warning",

        // Edit
        ["Undo"] = "General/undo",
        ["Redo"] = "General/redo",
        ["Copy"] = "General/copy",
        ["Paste"] = "General/paste",
        ["StampObject"] = "Actions/rubber_stamp",
        ["Search"] = "General/search",
        ["SearchAndReplaceObjects"] = "General/Find-and-replace",
        ["EditObjectColor"] = "General/edit",

        // Modes and camera
        ["Switch2DMode"] = "Actions/2DView",
        ["SwitchGeometryMode"] = "Actions/3DView",
        ["SwitchFaceEditMode"] = "Actions/TextureMode",
        ["SwitchObjectPlacementMode"] = "Toolbox/ObjectPlacement",
        ["SwitchLightingMode"] = "Actions/light_on",
        ["ResetCamera"] = "Actions/center_direction",
        ["ToggleFlyMode"] = "General/airplane",
        ["GizmoFollowsObject"] = "General/axis",

        // What the views draw and pick
        ["DrawPortals"] = "Actions/DrawPortals",
        ["DrawAllRooms"] = "Actions/DrawAllRooms",
        ["DrawHorizon"] = "Actions/horizon",
        ["DrawRoomNames"] = "Actions/generic_text",
        ["DrawCardinalDirections"] = "Actions/DrawCardinalDirections",
        ["DrawExtraBlendingModes"] = "Texture/Transparent_1",
        ["HideTransparentFaces"] = "Actions/AlphaTest",
        ["BilinearFilter"] = "General/blur",
        ["DrawWhiteTextureLightingOnly"] = "Actions/DrawUntexturedLights",
        ["ShowRealTintForObjects"] = "Actions/StaticTint",
        ["ShowRoomLightsOnObjects"] = "Objects/LightPoint",
        ["ShowFogBulbs"] = "Objects/Fog",
        ["ShowDistanceFog"] = "Actions/DistanceFog",
        ["ShowParticleEffects"] = "Actions/Flame",
        ["DrawIllegalSlopes"] = "General/Warning",
        ["DrawSeamCracks"] = "Actions/DrawSeamCracks",
        ["DrawSlideDirections"] = "Actions/Slide",
        ["DrawEnemyReach"] = "Actions/EnemyReach",
        ["AnimateTexturesAndEffects"] = "Misc/animations",
        ["DrawTriggerLinks"] = "Actions/DrawTriggerLinks",
        ["DrawDirectionMarks"] = "Actions/DrawDirectionMarks",
        ["DrawFlyModeCrosshair"] = "General/target",
        ["DisableGeometryPicking"] = "Actions/HideCustomGeometry_1",
        ["DisableHiddenRoomPicking"] = "Actions/HideHiddenRooms",

        // Rooms
        ["AddNewRoom"] = "General/plus_math",
        ["NewRoomUp"] = "Actions/NewRoomUp",
        ["NewRoomDown"] = "Actions/NewRoomDown",
        ["DuplicateRoom"] = "General/copy",
        ["CropRoom"] = "General/crop",
        ["SplitRoom"] = "Actions/Split",
        ["MergeRoomsHorizontally"] = "Actions/Merge",
        ["DeleteRooms"] = "General/trash",
        ["MoveRoomUp"] = "General/ArrowUp",
        ["MoveRoomDown"] = "General/ArrowDown",
        ["ExportRooms"] = "General/Export",
        ["SelectPreviousRoom"] = "Actions/back",
        ["EditRoomName"] = "General/edit",
        ["LockRoom"] = "General/Lock",
        ["HideRoom"] = "General/Invisible",
        ["ToggleFlipMap"] = "General/copy_link",

        // Items and objects
        ["AddWad"] = "General/plus_math",
        ["RemoveWads"] = "General/trash",
        ["AddItem"] = "General/plus_math",
        ["LocateItem"] = "General/target",
        ["AddCamera"] = "Objects/Camera",
        ["AddFlybyCamera"] = "Objects/movie_projector",
        ["AddSprite"] = "Objects/Sprite",
        ["AddSink"] = "Objects/tornado",
        ["AddSoundSource"] = "Objects/speaker",
        ["AddImportedGeometry"] = "Objects/custom-geometry",
        ["AddGhostBlock"] = "Objects/geometry-override",
        ["AddGhostBlocksToSelection"] = "Objects/geometry-override",
        ["AddMemo"] = "Objects/Memo",
        ["AddBoxVolume"] = "Objects/volume-box",
        ["AddSphereVolume"] = "Objects/volume-sphere",
        ["AddTrigger"] = "General/plus_math",

        // Lights
        ["AddPointLight"] = "Objects/LightPoint",
        ["AddShadow"] = "Objects/Shadow",
        ["AddSpotLight"] = "Objects/Spotlight",
        ["AddEffectLight"] = "Objects/Effect",
        ["AddSunLight"] = "Objects/sun",
        ["AddFogBulb"] = "Objects/Fog",

        // Sectors
        ["SetFloor"] = "Sectortype/Floor_1",
        ["SetCeiling"] = "Sectortype/Roof",
        ["SetWall"] = "Sectortype/Wall_1",
        ["SetBox"] = "Sectortype/Box",
        ["SetNotWalkable"] = "Sectortype/NotWalkable",
        ["SetMonkeyswing"] = "Sectortype/Monkey",
        ["SetDeath"] = "Sectortype/Death",
        ["AddPortal"] = "Sectortype/Portal",
        ["SetTriggerTriggerer"] = "Sectortype/TriggerTriggerer",
        ["SetBeetleCheckpoint"] = "Sectortype/Beetle",
        ["SetClimbPositiveZ"] = "Sectortype/ClimbNorth",
        ["SetClimbNegativeZ"] = "Sectortype/ClimbSouth_1",
        ["SetClimbNegativeX"] = "Sectortype/ClimbWest",
        ["SetClimbPositiveX"] = "Sectortype/ClimbEast",
        ["ToggleForceFloorSolid"] = "Sectortype/ForceSolidFloor",
        ["SetDiagonalFloorStep"] = "Sectortype/StepFloor_1",
        ["SetDiagonalCeilingStep"] = "Sectortype/StepCeiling",
        ["SetDiagonalWall"] = "Sectortype/DiagonalWall2",

        // Portals
        ["ToggleNoOpacity"] = "Texture/Solid",
        ["ToggleOpacity"] = "Texture/ToggleOpacity",
        ["ToggleOpacity2"] = "Texture/ToggleOpacity2",
        ["ToggleClassicPortalMirror"] = "Texture/MirrorPortal",

        // Textures and colors
        ["AddTexture"] = "General/plus_math",
        ["RemoveTextures"] = "General/trash",
        ["ConvertTexturesToPNG"] = "General/Import",
        ["RemapTexture"] = "General/crop",
        ["TextureFloor"] = "Texture/Floor2",
        ["TextureWalls"] = "Texture/Walls2",
        ["TextureCeiling"] = "Texture/Ceiling2",
        ["ClearAllTexturesInRoom"] = "Toolbox/Eraser",
        ["SearchTextures"] = "General/search",
        ["SetTextureInvisible"] = "General/Invisible",
        ["SetTextureDoubleSided"] = "Texture/DoubleSided_1",
        ["RotateTexture"] = "General/Rotate",
        ["MirrorTexture"] = "General/Mirror",
        ["EditAnimationRanges"] = "Misc/animations",
        ["ResetPalette"] = "Actions/refresh",
        ["SamplePaletteFromTextures"] = "Actions/TextureMode",

        // Settings
        ["EditLevelSettings"] = "General/settings",
        ["EditOptions"] = "General/options"
    };

    /// <summary>Gets the path of the icon of a command in <c>TombLib.Icons</c>.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns>The path, or <see langword="null"/> when the command has no icon.</returns>
    public static string? GetPath(string commandId)
        => All.GetValueOrDefault(commandId);
}
