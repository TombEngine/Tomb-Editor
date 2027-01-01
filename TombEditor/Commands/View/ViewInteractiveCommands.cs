#nullable enable

using TombEditor.Modes;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Settings;
using TombEditor.Viewport;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.Settings;

namespace TombEditor.Commands.View;

/// <summary>
/// The interactive commands of the type <see cref="CommandType.View"/>: their entries in the command table (<see cref="AddTo"/>) and the bodies that are more than one call. Every caller of an interactive id (the menu,
/// the toolbar, the keys, the host) runs the body of its entry, so every path runs the same code.
/// </summary>
/// <remarks>
/// The camera commands reach the 3D view through its requests (<see cref="ICameraRequests"/>); the draw and picking toggles flip a viewport setting and tell the views that
/// the configuration changed.
/// </remarks>
/// <param name="selection">The selection of the user.</param>
/// <param name="modes">The mode, the tool and the action of the editor.</param>
/// <param name="settings">The settings of the editor.</param>
/// <param name="announcer">Tells the views that the settings changed.</param>
/// <param name="camera">The requests to the 3D view.</param>
/// <param name="viewport">The state of the 3D view.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="text">The localized strings.</param>
internal sealed class ViewInteractiveCommands(
    ISelectionService selection,
    IModeService modes,
    ISettings settings,
    ISettingsAnnouncer announcer,
    ICameraRequests camera,
    IViewportService viewport,
    INotificationService notifications,
    ILocalizationService? text = null)
{
    private readonly ILocalizationService _text = text ?? new LocalizationService();

    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.View"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="commands">The command table.</param>
    public static void AddTo(InteractiveCommandTable commands)
    {
        InteractiveCommandTable<ViewInteractiveCommands> table = commands.For<ViewInteractiveCommands>();

        table.Add("ResetCamera", "Reset camera position", CommandType.View, static (view, _) => view.ResetCamera());
        table.Add("RelocateCamera", "Relocate camera", CommandType.View, static (view, _) => view.RelocateCamera());
        table.Add("PreviewCamera", "Preview camera or flyby sequence", CommandType.View, static (view, _) => view.PreviewCamera());
        table.Add("DrawPortals", "Draw portals", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowPortals));
        table.Add("DrawHorizon", "Draw horizon", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowHorizon));
        table.Add("DrawRoomNames", "Draw room names", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowRoomNames));
        table.Add("DrawIllegalSlopes", "Draw illegal slopes", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowIllegalSlopes));
        table.Add("DrawSeamCracks", "Draw seam cracks", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowSeamCracks));
        table.Add("DrawMoveables", "Draw moveables", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowMoveables));
        table.Add("DrawStatics", "Draw statics", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowStatics));
        table.Add("DrawImportedGeometry", "Draw imported geometry", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowImportedGeometry));
        table.Add("DrawGhostBlocks", "Draw ghost blocks", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowGhostBlocks));
        table.Add("DrawVolumes", "Draw volumes", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowVolumes));
        table.Add("DrawBoundingBoxes", "Draw bounding boxes", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowBoundingBoxes));
        table.Add("DrawOtherObjects", "Draw other objects", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowOtherObjects));
        table.Add("DrawLightRadius", "Draw light radius", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowLightRadius));
        table.Add("DrawSlideDirections", "Draw slide directions", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowSlideDirections));
        table.Add("DrawEnemyReach", "Draw enemy reach", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowEnemyReach));
        table.Add("AnimateTexturesAndEffects", "Animate textures and effects", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.AnimateTexturesAndEffects));
        table.Add("GizmoFollowsObject", "Gizmo arrows along the object", CommandType.View, static (view, _) => view.Toggle(GizmoSettings.ArrowsFollowObject));
        table.Add("DrawExtraBlendingModes", "Draw extra blending modes", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowExtraBlendingModes));
        table.Add("HideTransparentFaces", "Toggle in-editor transparency", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.HideTransparentFaces));
        table.Add("BilinearFilter", "Toggle bilinear filtering", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.BilinearFilter));
        table.Add("DrawWhiteTextureLightingOnly", "Draw untextured in Lighting Mode", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowLightingWhiteTextureOnly));
        table.Add("ShowRealTintForObjects", "Show real tint for objects", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowRealTintForObjects));
        table.Add("ShowRoomLightsOnObjects", "Show room lights on objects", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowRoomLightsOnObjects));
        table.Add("ShowFogBulbs", "Show fog bulbs", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowFogBulbs));
        table.Add("ShowDistanceFog", "Show distance fog", CommandType.View, static (view, _) => view.ToggleDistanceFog());
        table.Add("ShowParticleEffects", "Show particle effects", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowParticleEffects));
        table.Add("DisableGeometryPicking", "Disable geometry picking", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.DisablePickingForImportedGeometry));
        table.Add("DisableHiddenRoomPicking", "Disable hidden room picking", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.DisablePickingForHiddenRooms));
        table.Add("DrawAllRooms", "Draw all rooms", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowAllRooms));
        table.Add("DrawCardinalDirections", "Draw cardinal directions", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowCardinalDirections));
        table.Add("DrawFlyModeCrosshair", "Draw crosshair in fly mode", CommandType.View, static (view, _) => view.Toggle(ViewportSettings.ShowFlyModeCrosshair));
    }

    private void Toggle(SettingDescriptor<bool> setting)
        => SettingToggle.Toggle(settings, announcer, setting);

    // The view of the editor has no distance fog, so the user would see no change.
    private void ToggleDistanceFog()
    {
        Toggle(ViewportSettings.ShowDistanceFog);

        bool isSeen = modes.Mode == EditorMode.Lighting && (viewport.FlyMode || viewport.CameraPreview != CameraPreviewType.None);

        if (settings.Get(ViewportSettings.ShowDistanceFog) && !isSeen)
            notifications.Notify(_text["~TombEditor.Viewport.FogOnlyInFlight"], PopupType.Info);
    }

    private void ResetCamera()
        => camera.ResetCamera();

    private void RelocateCamera()
        => modes.SetAction(new EditorActionRelocateCamera());

    /// <summary>
    /// Turns the fly mode of the camera of the 3D view on or off, after a message that tells the keys that move the camera and end the fly mode. The entry is of the type
    /// <see cref="CommandType.General"/> (<see cref="Modes.GeneralInteractiveCommands"/>); the View group claims it with the other camera commands. A camera preview that runs ends first.
    /// </summary>
    public void ToggleFlyMode()
    {
        // The 3D view does not fly during a preview.
        if (viewport.CameraPreview != CameraPreviewType.None)
            camera.ToggleCameraPreview(false);

        notifications.NotifyOrClear("Push WASD keys to move around.\nPush ESC to exit fly mode.", PopupType.Info);
        camera.ToggleFlyMode(!viewport.FlyMode);
    }

    /// <summary>
    /// Ends the camera preview that runs; otherwise starts the preview of the selected flyby camera (its sequence) or of the selected camera. Fly mode and a selection of anything else are refused
    /// with a message.
    /// </summary>
    private void PreviewCamera()
    {
        if (viewport.CameraPreview != CameraPreviewType.None)
        {
            camera.ToggleCameraPreview(false);
            return;
        }

        if (viewport.FlyMode)
        {
            notifications.Refuse("Cannot preview camera or flyby sequence while in fly mode.", PopupType.Info);
            return;
        }

        // Determine which preview to start from selected object.
        if (selection.Object is FlybyCameraInstance flyby)
        {
            camera.ToggleCameraPreview(true, flyby);
        }
        else if (selection.Object is CameraInstance cam)
        {
            camera.ToggleCameraPreview(true, cam);
        }
        else
        {
            notifications.Refuse("Select a camera or flyby sequence first to preview.", PopupType.Info);
        }
    }
}
