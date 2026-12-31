#nullable enable

using TombEditor.Features.Panel3D.ObjectBrush;
using TombEditor.Settings;
using TombLib.Rendering;
using TombLib.Workbench.Settings;

namespace TombEditor.Controls.Panel3D;

/// <summary>
/// The settings that the 3D view reads while it draws a frame, moves the camera or follows the pointer, read once after each change of the settings
/// (<see cref="SettingsSnapshot{T}"/>).
/// </summary>
internal sealed class Panel3DSettings
{
    public required int DrawRoomsMaxDepth { get; init; }
    public required bool Antialias { get; init; }
    public required bool DrawFontOverlays { get; init; }
    public required bool UseRoomEditorDirections { get; init; }
    public required bool ShowFps { get; init; }
    public required bool UseSpritesForServiceObjects { get; init; }
    public required bool ProbeAttributesThroughPortals { get; init; }
    public required float LineWidth { get; init; }
    public required int ObjectQuality { get; init; }
    public required string FontName { get; init; }
    public required int FontSize { get; init; }
    public required bool FontIsBold { get; init; }
    public required bool AlwaysShowCurrentRoomBounds { get; init; }
    public required ObjectBrushSettings Brush { get; init; }
    public required float NavigationSpeedKeyRotate { get; init; }
    public required float NavigationSpeedKeyZoom { get; init; }
    public required float NavigationSpeedMouseRotate { get; init; }
    public required float NavigationSpeedMouseTranslate { get; init; }
    public required float NavigationSpeedMouseZoom { get; init; }
    public required bool InvertMouseZoom { get; init; }
    public required bool CursorWarping { get; init; }
    public required float DragMouseSensitivity { get; init; }
    public required int FlyModeMoveSpeed { get; init; }
    public required bool AllowTexturingInLightingMode { get; init; }
    public required bool RaiseConnectedDiagonalHalves { get; init; }
    public required float GizmoSize { get; init; }
    public required float GizmoTranslationConeSize { get; init; }
    public required float GizmoCenterCubeSize { get; init; }
    public required float GizmoScaleCubeSize { get; init; }
    public required float GizmoLineThickness { get; init; }
    public required bool GizmoArrowsFollowObject { get; init; }
    public required bool GizmoHasFixedSize { get; init; }
    public required ColorScheme Colors { get; init; }

    /// <summary>
    /// Reads the settings of the 3D view.
    /// </summary>
    /// <param name="settings">The settings of the editor.</param>
    /// <returns>The settings as they are now.</returns>
    public static Panel3DSettings Read(ISettings settings) => new()
    {
        DrawRoomsMaxDepth = settings.Get(ViewportSettings.DrawRoomsMaxDepth),
        Antialias = settings.Get(ViewportSettings.Antialias),
        DrawFontOverlays = settings.Get(ViewportSettings.DrawFontOverlays),
        UseRoomEditorDirections = settings.Get(ViewportSettings.UseRoomEditorDirections),
        ShowFps = settings.Get(ViewportSettings.ShowFps),
        UseSpritesForServiceObjects = settings.Get(ViewportSettings.UseSpritesForServiceObjects),
        ProbeAttributesThroughPortals = settings.Get(InterfaceSettings.ProbeAttributesThroughPortals),
        LineWidth = settings.Get(ViewportSettings.LineWidth),
        ObjectQuality = settings.Get(ViewportSettings.ObjectQuality),
        FontName = settings.Get(ViewportSettings.FontName),
        FontSize = settings.Get(ViewportSettings.FontSize),
        FontIsBold = settings.Get(ViewportSettings.FontIsBold),
        AlwaysShowCurrentRoomBounds = settings.Get(ViewportSettings.AlwaysShowCurrentRoomBounds),
        Brush = ObjectBrushSettings.Read(settings),
        NavigationSpeedKeyRotate = settings.Get(ViewportSettings.NavigationSpeedKeyRotate),
        NavigationSpeedKeyZoom = settings.Get(ViewportSettings.NavigationSpeedKeyZoom),
        NavigationSpeedMouseRotate = settings.Get(ViewportSettings.NavigationSpeedMouseRotate),
        NavigationSpeedMouseTranslate = settings.Get(ViewportSettings.NavigationSpeedMouseTranslate),
        NavigationSpeedMouseZoom = settings.Get(ViewportSettings.NavigationSpeedMouseZoom),
        InvertMouseZoom = settings.Get(ViewportSettings.InvertMouseZoom),
        CursorWarping = settings.Get(ViewportSettings.CursorWarping),
        DragMouseSensitivity = settings.Get(ViewportSettings.DragMouseSensitivity),
        FlyModeMoveSpeed = settings.Get(ViewportSettings.FlyModeMoveSpeed),
        AllowTexturingInLightingMode = settings.Get(ViewportSettings.AllowTexturingInLightingMode),
        RaiseConnectedDiagonalHalves = settings.Get(ViewportSettings.RaiseConnectedDiagonalHalves),
        GizmoSize = settings.Get(GizmoSettings.Size),
        GizmoTranslationConeSize = settings.Get(GizmoSettings.TranslationConeSize),
        GizmoCenterCubeSize = settings.Get(GizmoSettings.CenterCubeSize),
        GizmoScaleCubeSize = settings.Get(GizmoSettings.ScaleCubeSize),
        GizmoLineThickness = settings.Get(GizmoSettings.LineThickness),
        GizmoArrowsFollowObject = settings.Get(GizmoSettings.ArrowsFollowObject),
        GizmoHasFixedSize = settings.Get(GizmoSettings.HasFixedSize),
        Colors = ViewColorScheme.Read(settings)
    };
}
