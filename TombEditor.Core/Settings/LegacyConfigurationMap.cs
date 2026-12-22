using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Workbench.Settings;

namespace TombEditor.Settings;

/// <summary>
/// The settings that the old configuration file (<c>TombEditorConfiguration.xml</c>) kept as one plain value each (a number, a switch, a text or a choice),
/// by the name of their element, which is also the name of the property of the configuration that the editor reads while it runs.
/// </summary>
/// <remarks>
/// The other settings came from structured elements and have code of their own: the colors (<c>UI_ColorScheme</c>), the color theme, the last tools, the
/// toolbar, the layouts and the window places (<see cref="LegacyConfigurationReader"/>).
/// </remarks>
public static class LegacyConfigurationMap
{
    /// <summary>
    /// Gets the plain settings by the name of their element.
    /// </summary>
    public static IReadOnlyList<LegacySetting> PlainSettings { get; } =
    [
        new("Editor_UndoDepth", GeneralSettings.UndoDepth),
        new("Editor_ReloadFilesAutomaticallyWhenChanged", GeneralSettings.ReloadFilesAutomaticallyWhenChanged),
        new("Editor_OpenLastProjectOnStartup", GeneralSettings.OpenLastProjectOnStartup),
        new("Editor_AllowMultipleInstances", GeneralSettings.AllowMultipleInstances),
        new("Editor_RaiseConnectedDiagonalHalves", ViewportSettings.RaiseConnectedDiagonalHalves),
        new("Editor_DefaultProjectGameVersion", GeneralSettings.DefaultGameVersion),
        new("Editor_DefaultNewRoomSize", GeneralSettings.DefaultNewRoomSize),
        new("Editor_GridNewRoom", GeneralSettings.GridNewRoom),
        new("Editor_UseHalfPixelCorrectionOnPrjImport", GeneralSettings.UseHalfPixelCorrectionOnPrjImport),
        new("Editor_RespectFlybyPatchOnPrjImport", GeneralSettings.RespectFlybyPatchOnPrjImport),
        new("Editor_EnableStepHeightControlsForUnsupportedEngines", GeneralSettings.EnableStepHeightControlsForUnsupportedEngines),
        new("Editor_StepHeight", GeneralSettings.StepHeight),
        new("RenderingItem_NavigationSpeedMouseWheelZoom", ItemPreviewSettings.NavigationSpeedMouseWheelZoom),
        new("RenderingItem_NavigationSpeedMouseZoom", ItemPreviewSettings.NavigationSpeedMouseZoom),
        new("RenderingItem_NavigationSpeedMouseTranslate", ItemPreviewSettings.NavigationSpeedMouseTranslate),
        new("RenderingItem_NavigationSpeedMouseRotate", ItemPreviewSettings.NavigationSpeedMouseRotate),
        new("RenderingItem_FieldOfView", ItemPreviewSettings.FieldOfView),
        new("RenderingItem_Antialias", ItemPreviewSettings.Antialias),
        new("RenderingItem_HideInternalObjects", ItemPreviewSettings.HideInternalObjects),
        new("RenderingItem_ShowMultipleWadsPrompt", ItemPreviewSettings.ShowMultipleWadsPrompt),
        new("RenderingItem_Animate", ItemPreviewSettings.Animate),
        new("ContentBrowser_TileWidth", UiStateSettings.ContentBrowserTileWidth),
        new("Rendering3D_DrawRoomsMaxDepth", ViewportSettings.DrawRoomsMaxDepth),
        new("Rendering3D_NavigationSpeedKeyRotate", ViewportSettings.NavigationSpeedKeyRotate),
        new("Rendering3D_NavigationSpeedKeyZoom", ViewportSettings.NavigationSpeedKeyZoom),
        new("Rendering3D_NavigationSpeedMouseWheelZoom", ViewportSettings.NavigationSpeedMouseWheelZoom),
        new("Rendering3D_NavigationSpeedMouseZoom", ViewportSettings.NavigationSpeedMouseZoom),
        new("Rendering3D_NavigationSpeedMouseTranslate", ViewportSettings.NavigationSpeedMouseTranslate),
        new("Rendering3D_NavigationSpeedMouseRotate", ViewportSettings.NavigationSpeedMouseRotate),
        new("Rendering3D_DragMouseSensitivity", ViewportSettings.DragMouseSensitivity),
        new("Rendering3D_InvertMouseZoom", ViewportSettings.InvertMouseZoom),
        new("Rendering3D_LineWidth", ViewportSettings.LineWidth),
        new("Rendering3D_FieldOfView", ViewportSettings.FieldOfView),
        new("Rendering3D_DisablePickingForImportedGeometry", ViewportSettings.DisablePickingForImportedGeometry),
        new("Rendering3D_DisablePickingForHiddenRooms", ViewportSettings.DisablePickingForHiddenRooms),
        new("Rendering3D_ShowPortals", ViewportSettings.ShowPortals),
        new("Rendering3D_ShowHorizon", ViewportSettings.ShowHorizon),
        new("Rendering3D_ShowAllRooms", ViewportSettings.ShowAllRooms),
        new("Rendering3D_ShowIllegalSlopes", ViewportSettings.ShowIllegalSlopes),
        new("Rendering3D_ShowSeamCracks", ViewportSettings.ShowSeamCracks),
        new("Rendering3D_ShowMoveables", ViewportSettings.ShowMoveables),
        new("Rendering3D_ShowStatics", ViewportSettings.ShowStatics),
        new("Rendering3D_ShowImportedGeometry", ViewportSettings.ShowImportedGeometry),
        new("Rendering3D_ShowGhostBlocks", ViewportSettings.ShowGhostBlocks),
        new("Rendering3D_ShowVolumes", ViewportSettings.ShowVolumes),
        new("Rendering3D_ShowBoundingBoxes", ViewportSettings.ShowBoundingBoxes),
        new("Rendering3D_ShowOtherObjects", ViewportSettings.ShowOtherObjects),
        new("Rendering3D_ShowSlideDirections", ViewportSettings.ShowSlideDirections),
        new("Rendering3D_ShowFPS", ViewportSettings.ShowFps),
        new("Rendering3D_ShowRoomNames", ViewportSettings.ShowRoomNames),
        new("Rendering3D_ShowCardinalDirections", ViewportSettings.ShowCardinalDirections),
        new("Rendering3D_UseRoomEditorDirections", ViewportSettings.UseRoomEditorDirections),
        new("Rendering3D_ShowExtraBlendingModes", ViewportSettings.ShowExtraBlendingModes),
        new("Rendering3D_HideTransparentFaces", ViewportSettings.HideTransparentFaces),
        new("Rendering3D_BilinearFilter", ViewportSettings.BilinearFilter),
        new("Rendering3D_ShowLightingWhiteTextureOnly", ViewportSettings.ShowLightingWhiteTextureOnly),
        new("Rendering3D_Backend", ViewportSettings.Backend),
        new("Rendering3D_FontName", ViewportSettings.FontName),
        new("Rendering3D_FontSize", ViewportSettings.FontSize),
        new("Rendering3D_FontIsBold", ViewportSettings.FontIsBold),
        new("Rendering3D_DrawFontOverlays", ViewportSettings.DrawFontOverlays),
        new("Rendering3D_Antialias", ViewportSettings.Antialias),
        new("Rendering3D_SafeMode", ViewportSettings.SafeMode),
        new("Rendering3D_ResetCameraOnRoomSwitch", ViewportSettings.ResetCameraOnRoomSwitch),
        new("Rendering3D_AnimateCameraOnDoubleClickRoomSwitch", ViewportSettings.AnimateCameraOnDoubleClickRoomSwitch),
        new("Rendering3D_AnimateCameraOnRelocation", ViewportSettings.AnimateCameraOnRelocation),
        new("Rendering3D_AnimateCameraOnReset", ViewportSettings.AnimateCameraOnReset),
        new("Rendering3D_AnimateGhostBlockUnfolding", ViewportSettings.AnimateGhostBlockUnfolding),
        new("Rendering3D_AllowTexturingInLightingMode", ViewportSettings.AllowTexturingInLightingMode),
        new("Rendering3D_AlwaysShowCurrentRoomBounds", ViewportSettings.AlwaysShowCurrentRoomBounds),
        new("Rendering3D_SelectObjectsInAnyRoom", ViewportSettings.SelectObjectsInAnyRoom),
        new("Rendering3D_AutoswitchCurrentRoom", ViewportSettings.AutoswitchCurrentRoom),
        new("Rendering3D_SelectSplitSectorHalves", ViewportSettings.SelectSplitSectorHalves),
        new("Rendering3D_AutoBookmarkSelectedObject", ViewportSettings.AutoBookmarkSelectedObject),
        new("Rendering3D_CursorWarping", ViewportSettings.CursorWarping),
        new("Rendering3D_FlyModeMoveSpeed", ViewportSettings.FlyModeMoveSpeed),
        new("Rendering3D_ShowLightRadius", ViewportSettings.ShowLightRadius),
        new("Rendering3D_HighQualityLightPreview", ViewportSettings.HighQualityLightPreview),
        new("Rendering3D_ShowRealTintForObjects", ViewportSettings.ShowRealTintForObjects),
        new("Rendering3D_UseSpritesForServiceObjects", ViewportSettings.UseSpritesForServiceObjects),
        new("Rendering3D_ObjectQuality", ViewportSettings.ObjectQuality),
        new("Map2D_NavigationMinZoom", Map2DSettings.NavigationMinZoom),
        new("Map2D_NavigationMaxZoom", Map2DSettings.NavigationMaxZoom),
        new("Map2D_NavigationSpeedMouseWheelZoom", Map2DSettings.NavigationSpeedMouseWheelZoom),
        new("Map2D_NavigationSpeedMouseZoom", Map2DSettings.NavigationSpeedMouseZoom),
        new("Map2D_NavigationSpeedKeyZoom", Map2DSettings.NavigationSpeedKeyZoom),
        new("Map2D_NavigationSpeedKeyMove", Map2DSettings.NavigationSpeedKeyMove),
        new("Map2D_ShowTimes", UiStateSettings.Map2DHintShownCount),
        new("TextureMap_NavigationMinZoom", TextureMapSettings.NavigationMinZoom),
        new("TextureMap_NavigationMaxZoom", TextureMapSettings.NavigationMaxZoom),
        new("TextureMap_NavigationSpeedMouseWheelZoom", TextureMapSettings.NavigationSpeedMouseWheelZoom),
        new("TextureMap_NavigationSpeedMouseZoom", TextureMapSettings.NavigationSpeedMouseZoom),
        new("TextureMap_NavigationSpeedKeyZoom", TextureMapSettings.NavigationSpeedKeyZoom),
        new("TextureMap_NavigationSpeedKeyMove", TextureMapSettings.NavigationSpeedKeyMove),
        new("TextureMap_DrawSelectionDirectionIndicators", TextureMapSettings.DrawSelectionDirectionIndicators),
        new("TextureMap_MouseWheelMovesTheTextureInsteadOfZooming", TextureMapSettings.MouseWheelMovesTheTextureInsteadOfZooming),
        new("TextureMap_PickTextureWithoutAttributes", TextureMapSettings.PickTextureWithoutAttributes),
        new("TextureMap_ResetAttributesOnNewSelection", TextureMapSettings.ResetAttributesOnNewSelection),
        new("TextureMap_WarnAboutIncorrectAttributes", TextureMapSettings.WarnAboutIncorrectAttributes),
        new("TextureMap_TileSelectionSize", UiStateSettings.TextureMapTileSelectionSize),
        new("Palette_TextureSamplingMode", UiStateSettings.PaletteTextureSamplingMode),
        new("Palette_PickColorFromSelectedObject", InterfaceSettings.PickColorFromSelectedObject),
        new("NodeEditor_Size", NodeEditorSettings.Size),
        new("NodeEditor_DefaultNodeWidth", NodeEditorSettings.DefaultNodeWidth),
        new("NodeEditor_GridStep", NodeEditorSettings.GridStep),
        new("NodeEditor_LinksAsRopes", NodeEditorSettings.LinksAsRopes),
        new("NodeEditor_ShowGrips", NodeEditorSettings.ShowGrips),
        new("NodeEditor_DefaultEventMode", NodeEditorSettings.DefaultEventMode),
        new("NodeEditor_DefaultEventToEdit", NodeEditorSettings.DefaultEventToEdit),
        new("NodeEditor_DefaultGlobalEventToEdit", NodeEditorSettings.DefaultGlobalEventToEdit),
        new("Gizmo_Size", GizmoSettings.Size),
        new("Gizmo_TranslationConeSize", GizmoSettings.TranslationConeSize),
        new("Gizmo_CenterCubeSize", GizmoSettings.CenterCubeSize),
        new("Gizmo_ScaleCubeSize", GizmoSettings.ScaleCubeSize),
        new("Gizmo_LineThickness", GizmoSettings.LineThickness),
        new("ObjectBrush_Shape", UiStateSettings.ObjectBrushShape),
        new("ObjectBrush_Radius", UiStateSettings.ObjectBrushRadius),
        new("ObjectBrush_Density", UiStateSettings.ObjectBrushDensity),
        new("ObjectBrush_Rotation", UiStateSettings.ObjectBrushRotation),
        new("ObjectBrush_ScaleMin", UiStateSettings.ObjectBrushScaleMin),
        new("ObjectBrush_ScaleMax", UiStateSettings.ObjectBrushScaleMax),
        new("ObjectBrush_RandomizeRotation", UiStateSettings.ObjectBrushRandomizeRotation),
        new("ObjectBrush_FollowMouseDirection", UiStateSettings.ObjectBrushFollowMouseDirection),
        new("ObjectBrush_Orthogonal", UiStateSettings.ObjectBrushOrthogonal),
        new("ObjectBrush_RandomizeScale", UiStateSettings.ObjectBrushRandomizeScale),
        new("ObjectBrush_PlaceInAdjacentRooms", UiStateSettings.ObjectBrushPlaceInAdjacentRooms),
        new("ObjectBrush_FitToGround", UiStateSettings.ObjectBrushFitToGround),
        new("ObjectBrush_AlignToGrid", UiStateSettings.ObjectBrushAlignToGrid),
        new("ObjectBrush_ShowTextures", UiStateSettings.ObjectBrushShowTextures),
        new("AutoSave_Enable", GeneralSettings.AutoSaveEnabled),
        new("AutoSave_TimeInSeconds", GeneralSettings.AutoSaveIntervalSeconds),
        new("AutoSave_DateTimeFormat", GeneralSettings.AutoSaveDateTimeFormat),
        new("AutoSave_CleanupEnable", GeneralSettings.AutoSaveCleanupEnabled),
        new("AutoSave_CleanupMaxAutoSaves", GeneralSettings.AutoSaveCleanupMaxCount),
        new("AutoSave_NamePutDateFirst", GeneralSettings.AutoSaveNamePutDateFirst),
        new("AutoSave_NameSeparator", GeneralSettings.AutoSaveNameSeparator),
        new("UI_AutoFillTriggerTypesForSwitchAndKey", InterfaceSettings.AutoFillTriggerTypesForSwitchAndKey),
        new("UI_AutoSwitchRoomToOutsideOnAppliedInvisibleTexture", InterfaceSettings.AutoSwitchRoomToOutsideOnAppliedInvisibleTexture),
        new("UI_DiscardSelectionOnModeSwitch", InterfaceSettings.DiscardSelectionOnModeSwitch),
        new("UI_ProbeAttributesThroughPortals", InterfaceSettings.ProbeAttributesThroughPortals),
        new("UI_SetAttributesAtOnce", InterfaceSettings.SetAttributesAtOnce),
        new("UI_OnlyShowSmallMessageWhenRoomIsLocked", InterfaceSettings.OnlyShowSmallMessageWhenRoomIsLocked),
        new("UI_WarnBeforeDeletingObjects", InterfaceSettings.WarnBeforeDeletingObjects),
        new("UI_GenerateRoomDescriptions", InterfaceSettings.GenerateRoomDescriptions),
        new("UI_AutoSwitchSectorColoringInfo", InterfaceSettings.AutoSwitchSectorColoringInfo),
        new("Log_WriteToFile", GeneralSettings.LogWriteToFile),
        new("Log_ArchiveN", GeneralSettings.LogArchiveCount),
        new("Log_MinLevel", GeneralSettings.LogMinimumLevel, PropertyName: "Log_MinLevelSerialized"),
        new("GeometryIO_LastUsedGeometryImportPresetName", UiStateSettings.GeometryImportPreset, NullWhenEmpty: true),
        new("GeometryIO_LastUsedGeometryExportPresetName", UiStateSettings.GeometryExportPreset, NullWhenEmpty: true),
        new("Window_ActiveLayoutName", UiStateSettings.ActiveLayoutName),
        new("Window_FormEventSetEditor_SplitterDistance", UiStateSettings.EventSetEditorSplitterDistance)
    ];

    /// <summary>
    /// Finds the plain setting of an element.
    /// </summary>
    /// <param name="elementName">The name of the element.</param>
    /// <returns>The setting, or <see langword="null"/> when the element holds no plain setting.</returns>
    public static LegacySetting? Find(string elementName)
        => s_byElement.GetValueOrDefault(elementName);

    private static readonly Dictionary<string, LegacySetting> s_byElement = PlainSettings.ToDictionary(static setting => setting.ElementName, StringComparer.Ordinal);
}

/// <summary>
/// A plain setting of the old configuration.
/// </summary>
/// <param name="ElementName">The name of its element in the old file.</param>
/// <param name="Descriptor">The setting that holds it now.</param>
/// <param name="PropertyName">The name of the property of the configuration of the editor, or <see langword="null"/> when it is <paramref name="ElementName"/>.</param>
/// <param name="NullWhenEmpty">Whether the property holds <see langword="null"/> where the setting holds an empty text (no choice made).</param>
public sealed record LegacySetting(string ElementName, SettingDescriptor Descriptor, string? PropertyName = null, bool NullWhenEmpty = false)
{
    /// <summary>
    /// Gets the name of the property of the configuration of the editor.
    /// </summary>
    public string Property => PropertyName ?? ElementName;
}
