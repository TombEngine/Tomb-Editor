#nullable enable

using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Commands.View;

/// <summary>
/// The interactive commands of the type <see cref="CommandType.View"/>: their entries in the command table (<see cref="AddTo"/>) and the bodies that are more than one call. Every caller of an interactive id (the menu,
/// the toolbar, the keys, the host) runs the body of its entry, so every path runs the same code.
/// </summary>
/// <remarks>
/// The camera commands reach the 3D view through the requests of the editor, which raise the legacy events after the view; the draw and picking toggles flip a viewport setting and tell the views that
/// the configuration changed.
/// </remarks>
internal static class ViewInteractiveCommands
{
    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.View"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="table">The command table.</param>
    public static void AddTo(InteractiveCommandTable table)
    {
        table.Add("ResetCamera", "Reset camera position", CommandType.View, args => args.Editor.ResetCamera());
        table.Add("RelocateCamera", "Relocate camera", CommandType.View, args => args.Editor.Action = new EditorActionRelocateCamera());
        table.Add("PreviewCamera", "Preview camera or flyby sequence", CommandType.View, args => PreviewCamera(args.Editor));
        table.Add("DrawPortals", "Draw portals", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.ShowPortals));
        table.Add("DrawHorizon", "Draw horizon", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.ShowHorizon));
        table.Add("DrawRoomNames", "Draw room names", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.ShowRoomNames));
        table.Add("DrawIllegalSlopes", "Draw illegal slopes", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.ShowIllegalSlopes));
        table.Add("DrawSeamCracks", "Draw seam cracks", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.ShowSeamCracks));
        table.Add("DrawMoveables", "Draw moveables", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.ShowMoveables));
        table.Add("DrawStatics", "Draw statics", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.ShowStatics));
        table.Add("DrawImportedGeometry", "Draw imported geometry", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.ShowImportedGeometry));
        table.Add("DrawGhostBlocks", "Draw ghost blocks", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.ShowGhostBlocks));
        table.Add("DrawVolumes", "Draw volumes", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.ShowVolumes));
        table.Add("DrawBoundingBoxes", "Draw bounding boxes", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.ShowBoundingBoxes));
        table.Add("DrawOtherObjects", "Draw other objects", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.ShowOtherObjects));
        table.Add("DrawLightRadius", "Draw light radius", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.ShowLightRadius));
        table.Add("DrawSlideDirections", "Draw slide directions", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.ShowSlideDirections));
        table.Add("DrawExtraBlendingModes", "Draw extra blending modes", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.ShowExtraBlendingModes));
        table.Add("HideTransparentFaces", "Toggle in-editor transparency", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.HideTransparentFaces));
        table.Add("BilinearFilter", "Toggle bilinear filtering", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.BilinearFilter));
        table.Add("DrawWhiteTextureLightingOnly", "Draw untextured in Lighting Mode", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.ShowLightingWhiteTextureOnly));
        table.Add("ShowRealTintForObjects", "Show real tint for objects", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.ShowRealTintForObjects));
        table.Add("DisableGeometryPicking", "Disable geometry picking", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.DisablePickingForImportedGeometry));
        table.Add("DisableHiddenRoomPicking", "Disable hidden room picking", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.DisablePickingForHiddenRooms));
        table.Add("DrawAllRooms", "Draw all rooms", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.ShowAllRooms));
        table.Add("DrawCardinalDirections", "Draw cardinal directions", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.ShowCardinalDirections));
        table.Add("DrawFlyModeCrosshair", "Draw crosshair in fly mode", CommandType.View, args => SettingToggle.Toggle(args.Editor, ViewportSettings.ShowFlyModeCrosshair));
    }

    /// <summary>
    /// Turns the fly mode of the camera of the 3D view on or off, after a message that tells the keys that move the camera and end the fly mode. The entry is of the type
    /// <see cref="CommandType.General"/> (<see cref="Modes.GeneralInteractiveCommands"/>); the View group claims it with the other camera commands. A camera preview that runs ends first.
    /// </summary>
    /// <param name="editor">The editor.</param>
    public static void ToggleFlyMode(Editor editor)
    {
        // The 3D view does not fly during a preview.
        if (editor.CameraPreviewMode != CameraPreviewType.None)
            editor.ToggleCameraPreview(false);

        editor.SendMessage("Push WASD keys to move around.\nPush ESC to exit fly mode.", PopupType.Info);
        editor.ToggleFlyMode(!editor.FlyMode);
    }

    /// <summary>
    /// Ends the camera preview that runs; otherwise starts the preview of the selected flyby camera (its sequence) or of the selected camera. Fly mode and a selection of anything else are refused
    /// with a message.
    /// </summary>
    /// <param name="editor">The editor.</param>
    private static void PreviewCamera(Editor editor)
    {
        if (editor.CameraPreviewMode != CameraPreviewType.None)
        {
            editor.ToggleCameraPreview(false);
            return;
        }

        if (editor.FlyMode)
        {
            editor.SendMessage("Cannot preview camera or flyby sequence while in fly mode.", PopupType.Info);
            return;
        }

        // Determine which preview to start from selected object.
        if (editor.SelectedObject is FlybyCameraInstance flyby)
        {
            editor.ToggleCameraPreview(true, flyby);
        }
        else if (editor.SelectedObject is CameraInstance cam)
        {
            editor.ToggleCameraPreview(true, cam);
        }
        else
        {
            editor.SendMessage("Select a camera or flyby sequence first to preview.", PopupType.Info);
        }
    }
}
