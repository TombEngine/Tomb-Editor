#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TombEditor.Commands;
using TombEditor.Settings;
using TombLib.Icons;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Features.Toolbar;

internal enum ToolbarButtonKind { Button, Toggle, Menu }

/// <summary>
/// One configurable toolbar entry. <see cref="Token"/> is the short identifier persisted in
/// <see cref="UiStateSettings.ToolbarButtons"/> (and shown in the Customize dialog); the remaining fields
/// describe how to build the matching WPF control.
/// </summary>
internal sealed record ToolbarButtonSpec(
    string Token,
    string Command,
    ToolbarButtonKind Kind = ToolbarButtonKind.Button,
    EditorMode? ActiveMode = null,
    SettingDescriptor<bool>? Flag = null,
    PortalOpacity? PortalOpacity = null,
    PortalEffectType? PortalEffect = null,
    ToolbarMenuSpec? Menu = null)
{
    /// <summary>Gets the path of the icon in <c>TombLib.Icons</c>: the one of the menu or of the command (<see cref="CommandIcons"/>).</summary>
    public string Icon => Menu?.Icon ?? CommandIcons.All[Command];
}

/// <summary>
/// Maps the toolbar tokens stored in <see cref="UiStateSettings.ToolbarButtons"/> to the controls that
/// the WPF toolbar builds at runtime, so the Customize dialog actually drives the layout.
/// </summary>
internal static class ToolbarButtonRegistry
{
    public const string SeparatorToken = "|";
    public const string DrawObjectsToken = "DrawObjects";
    public const string DrawEffectsToken = "DrawEffects";

    private static readonly ToolbarMenuSpec _drawEffectsMenu = new("Draw effects", "Actions/DrawEffects",
    [
        [
            ("AnimateTexturesAndEffects", ViewportSettings.AnimateTexturesAndEffects),
            ("DrawTriggerLinks", ViewportSettings.ShowTriggerLinks),
            ("DrawDirectionMarks", ViewportSettings.ShowDirectionMarks),
            ("DrawExtraBlendingModes", ViewportSettings.ShowExtraBlendingModes),
            ("HideTransparentFaces", ViewportSettings.HideTransparentFaces),
            ("BilinearFilter", ViewportSettings.BilinearFilter),
        ],
        [
            ("ShowRealTintForObjects", ViewportSettings.ShowRealTintForObjects),
            ("ShowRoomLightsOnObjects", ViewportSettings.ShowRoomLightsOnObjects),
        ],
        [
            ("ShowFogBulbs", ViewportSettings.ShowFogBulbs),
            ("ShowDistanceFog", ViewportSettings.ShowDistanceFog),
            ("ShowParticleEffects", ViewportSettings.ShowParticleEffects),
        ],
    ]);

    private static readonly ToolbarMenuSpec _drawObjectsMenu = new("Draw objects", "Actions/DrawObjects",
    [
        [
            ("DrawMoveables", ViewportSettings.ShowMoveables),
            ("DrawStatics", ViewportSettings.ShowStatics),
            ("DrawImportedGeometry", ViewportSettings.ShowImportedGeometry),
            ("DrawGhostBlocks", ViewportSettings.ShowGhostBlocks),
            ("DrawVolumes", ViewportSettings.ShowVolumes),
            ("DrawBoundingBoxes", ViewportSettings.ShowBoundingBoxes),
            ("DrawOtherObjects", ViewportSettings.ShowOtherObjects),
            ("DrawLightRadius", ViewportSettings.ShowLightRadius),
        ],
    ]);

    private static readonly ToolbarButtonSpec[] _specs =
    {
        // Editor modes
        new("2D", "Switch2DMode", ToolbarButtonKind.Toggle, ActiveMode: EditorMode.Map2D),
        new("3D", "SwitchGeometryMode", ToolbarButtonKind.Toggle, ActiveMode: EditorMode.Geometry),
        new("FaceEdit", "SwitchFaceEditMode", ToolbarButtonKind.Toggle, ActiveMode: EditorMode.FaceEdit),
        new("ObjectPlacement", "SwitchObjectPlacementMode", ToolbarButtonKind.Toggle, ActiveMode: EditorMode.ObjectPlacement),
        new("LightingMode", "SwitchLightingMode", ToolbarButtonKind.Toggle, ActiveMode: EditorMode.Lighting),

        // Undo / redo
        new("Undo", "Undo"),
        new("Redo", "Redo"),

        // Camera
        new("CenterCamera", "ResetCamera"),
        new("ToggleFlyMode", "ToggleFlyMode", ToolbarButtonKind.Toggle),
        new("GizmoFollowsObject", "GizmoFollowsObject", ToolbarButtonKind.Toggle, Flag: GizmoSettings.ArrowsFollowObject),

        // Draw flags
        new("DrawPortals", "DrawPortals", ToolbarButtonKind.Toggle, Flag: ViewportSettings.ShowPortals),
        new("DrawAllRooms", "DrawAllRooms", ToolbarButtonKind.Toggle, Flag: ViewportSettings.ShowAllRooms),
        new("DrawHorizon", "DrawHorizon", ToolbarButtonKind.Toggle, Flag: ViewportSettings.ShowHorizon),
        new("DrawRoomNames", "DrawRoomNames", ToolbarButtonKind.Toggle, Flag: ViewportSettings.ShowRoomNames),
        new("DrawCardinalDirections", "DrawCardinalDirections", ToolbarButtonKind.Toggle, Flag: ViewportSettings.ShowCardinalDirections),
        new("DrawExtraBlendingModes", "DrawExtraBlendingModes", ToolbarButtonKind.Toggle, Flag: ViewportSettings.ShowExtraBlendingModes),
        new("HideTransparentFaces", "HideTransparentFaces", ToolbarButtonKind.Toggle, Flag: ViewportSettings.HideTransparentFaces),
        new("BilinearFilter", "BilinearFilter", ToolbarButtonKind.Toggle, Flag: ViewportSettings.BilinearFilter),
        new("DrawWhiteLighting", "DrawWhiteTextureLightingOnly", ToolbarButtonKind.Toggle, Flag: ViewportSettings.ShowLightingWhiteTextureOnly),
        new("DrawStaticTint", "ShowRealTintForObjects", ToolbarButtonKind.Toggle, Flag: ViewportSettings.ShowRealTintForObjects),
        new("DrawRoomLightsOnObjects", "ShowRoomLightsOnObjects", ToolbarButtonKind.Toggle, Flag: ViewportSettings.ShowRoomLightsOnObjects),
        new("DrawFogBulbs", "ShowFogBulbs", ToolbarButtonKind.Toggle, Flag: ViewportSettings.ShowFogBulbs),
        new("DrawDistanceFog", "ShowDistanceFog", ToolbarButtonKind.Toggle, Flag: ViewportSettings.ShowDistanceFog),
        new("DrawParticleEffects", "ShowParticleEffects", ToolbarButtonKind.Toggle, Flag: ViewportSettings.ShowParticleEffects),
        new("DrawIllegalSlopes", "DrawIllegalSlopes", ToolbarButtonKind.Toggle, Flag: ViewportSettings.ShowIllegalSlopes),
        new("DrawSeamCracks", "DrawSeamCracks", ToolbarButtonKind.Toggle, Flag: ViewportSettings.ShowSeamCracks),
        new("DrawSlideDirections", "DrawSlideDirections", ToolbarButtonKind.Toggle, Flag: ViewportSettings.ShowSlideDirections),
        new("DrawEnemyReach", "DrawEnemyReach", ToolbarButtonKind.Toggle, Flag: ViewportSettings.ShowEnemyReach),
        new("AnimateTexturesAndEffects", "AnimateTexturesAndEffects", ToolbarButtonKind.Toggle, Flag: ViewportSettings.AnimateTexturesAndEffects),
        new("DrawTriggerLinks", "DrawTriggerLinks", ToolbarButtonKind.Toggle, Flag: ViewportSettings.ShowTriggerLinks),
        new("DrawDirectionMarks", "DrawDirectionMarks", ToolbarButtonKind.Toggle, Flag: ViewportSettings.ShowDirectionMarks),
        new("DrawFlyModeCrosshair", "DrawFlyModeCrosshair", ToolbarButtonKind.Toggle, Flag: ViewportSettings.ShowFlyModeCrosshair),
        new("DisableGeometryPicking", "DisableGeometryPicking", ToolbarButtonKind.Toggle, Flag: ViewportSettings.DisablePickingForImportedGeometry),
        new("DisableHiddenRoomPicking", "DisableHiddenRoomPicking", ToolbarButtonKind.Toggle, Flag: ViewportSettings.DisablePickingForHiddenRooms),
        new(DrawEffectsToken, "", ToolbarButtonKind.Menu, Menu: _drawEffectsMenu),
        new(DrawObjectsToken, "", ToolbarButtonKind.Menu, Menu: _drawObjectsMenu),

        // Flipmap + clipboard
        new("FlipMap", "ToggleFlipMap", ToolbarButtonKind.Toggle),
        new("Copy", "Copy"),
        new("Paste", "Paste"),
        new("Stamp", "StampObject"),

        // Portal opacity / effect
        new("OpacityNone", "ToggleNoOpacity", ToolbarButtonKind.Toggle, PortalOpacity: TombLib.LevelData.PortalOpacity.None),
        new("OpacitySolidFaces", "ToggleOpacity", ToolbarButtonKind.Toggle, PortalOpacity: TombLib.LevelData.PortalOpacity.SolidFaces),
        new("OpacityTraversableFaces", "ToggleOpacity2", ToolbarButtonKind.Toggle, PortalOpacity: TombLib.LevelData.PortalOpacity.TraversableFaces),
        new("Mirror", "ToggleClassicPortalMirror", ToolbarButtonKind.Toggle, PortalEffect: PortalEffectType.ClassicMirror),

        // Add object
        new("AddCamera", "AddCamera"),
        new("AddSprite", "AddSprite"),
        new("AddFlybyCamera", "AddFlybyCamera"),
        new("AddSink", "AddSink"),
        new("AddSoundSource", "AddSoundSource"),
        new("AddImportedGeometry", "AddImportedGeometry"),
        new("AddGhostBlock", "AddGhostBlock"),
        new("AddMemo", "AddMemo"),
        new("AddBoxVolume", "AddBoxVolume"),
        new("AddSphereVolume", "AddSphereVolume"),

        // Build
        new("CompileLevel", "BuildLevel"),
        new("CompileLevelAndPlay", "BuildAndPlay"),
        new("CompileAndPlayPreview", "BuildAndPlayPreview"),

        // Quick texture targets
        new("TextureFloor", "TextureFloor"),
        new("TextureCeiling", "TextureCeiling"),
        new("TextureWalls", "TextureWalls"),

        // Misc tools
        new("EditLevelSettings", "EditLevelSettings"),
        new("Search", "Search"),
        new("SearchAndReplaceObjects", "SearchAndReplaceObjects"),
    };

    private static readonly Dictionary<string, ToolbarButtonSpec> _byToken =
        _specs.ToDictionary(s => s.Token);

    /// <summary>Every toolbar button, in its canonical order.</summary>
    internal static IReadOnlyList<ToolbarButtonSpec> Specs => _specs;

    /// <summary>All known toolbar tokens, in their canonical order (used as the Customize dialog universe).</summary>
    public static IReadOnlyList<string> AllTokens { get; } = _specs.Select(s => s.Token).ToList();

    public static bool TryGet(string token, out ToolbarButtonSpec spec) => _byToken.TryGetValue(token, out spec!);

    /// <summary>Builds the simple Button / ToggleButton for a token (<see cref="ToolbarDropDown"/> builds the ones with a menu).</summary>
    public static ButtonBase CreateButton(ToolbarButtonSpec spec)
    {
        ButtonBase button = spec.Kind == ToolbarButtonKind.Toggle ? new ToggleButton() : new Button();
        button.Content = new Image { Source = IconSources.LoadLive(spec.Icon) };

        EditorToolButton.SetCommand(button, spec.Command);

        return button;
    }
}
