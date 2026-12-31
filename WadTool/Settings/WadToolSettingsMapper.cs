#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using System.Reflection;
using TombLib;

namespace WadTool.Settings;

/// <summary>
/// Converts between the settings document (<see cref="WadToolSettings"/>) and the mutable configuration (<see cref="Configuration"/>) that a session reads and writes in
/// place. Both conversions are pure: they touch nothing but their arguments.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="FromConfiguration"/> and <see cref="ToConfiguration"/> map every property of the configuration except the two that
/// <see cref="UnmappedProperties"/> names; a test pins that, so a property that is added to the configuration and not mapped here fails it. The place and size of the windows are
/// found by the names <c>Window_&lt;key&gt;_Position</c>, <c>_Size</c> and <c>_Maximized</c> that the shared window helper uses, so a new window needs no line here.
/// </para>
/// <para>
/// The properties of <see cref="WadToolSettingsChanges.WithoutConfiguration"/> have no counterpart in the configuration: <see cref="FromConfiguration"/> leaves them empty and <see cref="ToConfiguration"/> ignores them.
/// </para>
/// </remarks>
public static class WadToolSettingsMapper
{
    /// <summary>
    /// The public properties of <see cref="Configuration"/> that no setting stands for, each with the reason. A test requires that every other property is mapped.
    /// </summary>
    public static IReadOnlyDictionary<string, string> UnmappedProperties { get; } = new Dictionary<string, string>
    {
        [nameof(Configuration.UI_FormColor_Brightness)] = "The brightness of the earliest versions; the migration turns it into a theme (WadToolSettingsMigration.FromLegacy) and it is never written back.",
        [nameof(Configuration.Log_MinLevelSerialized)] = "The XML spelling of Log_MinLevel; the setting is LogMinLevel."
    };

    private static readonly IReadOnlyList<WindowAccessors> s_windows = FindWindows();

    /// <summary>Makes the settings that stand for a configuration.</summary>
    /// <param name="configuration">The configuration, which is not changed.</param>
    /// <returns>The settings, with an entry for every window of the configuration and no recent files.</returns>
    public static WadToolSettings FromConfiguration(Configuration configuration)
    {
        var windows = new Dictionary<string, WadToolWindowPlacement>(StringComparer.Ordinal);

        foreach (var window in s_windows)
            windows[window.Key] = window.Read(configuration);

        var color = configuration.RenderingItem_BackgroundColor;

        return new WadToolSettings
        {
            LogMinLevel = configuration.Log_MinLevel.Name,
            LogWriteToFile = configuration.Log_WriteToFile,
            LogArchiveCount = configuration.Log_ArchiveN,
            AllowWadDecryption = configuration.Tool_AllowTRNGDecryption,
            MakeEmptyWadAtStartup = configuration.Tool_MakeEmptyWadAtStartup,
            AutoConsolidateTexturesOnCopy = configuration.Tool_AutoConsolidateTexturesOnCopy,
            ReferenceProject = configuration.Tool_ReferenceProject,
            ColorThemeId = configuration.UI_ColorTheme,
            AnimationEditorUndoDepth = configuration.AnimationEditor_UndoDepth,
            AnimationEditorRewindAfterChainPlayback = configuration.AnimationEditor_RewindAfterChainPlayback,
            AnimationEditorScrollGrid = configuration.AnimationEditor_ScrollGrid,
            AnimationEditorRecoverGridAfterPositionChange = configuration.AnimationEditor_RecoverGridAfterPositionChange,
            AnimationEditorShowGrid = configuration.AnimationEditor_ShowGrid,
            AnimationEditorShowCollisionBox = configuration.AnimationEditor_ShowCollisionBox,
            AnimationEditorShowGizmo = configuration.AnimationEditor_ShowGizmo,
            AnimationEditorSmoothAnimation = configuration.AnimationEditor_SmoothAnimation,
            AnimationEditorChainPlayback = configuration.AnimationEditor_ChainPlayback,
            AnimationEditorSoundPreview = configuration.AnimationEditor_SoundPreview,
            AnimationEditorClampStateChangeValues = configuration.AnimationEditor_ClampStateChangeValues,
            AnimationEditorShowSkin = configuration.AnimationEditor_ShowSkin,
            AnimationEditorDockLayout = configuration.AnimationEditor_DockLayout,
            AnimationEditorDockLayoutVersion = configuration.AnimationEditor_DockLayoutVersion,
            MeshEditorMouseWheelMovesTheTextureInsteadOfZooming = configuration.MeshEditor_MouseWheelMovesTheTextureInsteadOfZooming,
            MeshEditorDrawGrid = configuration.MeshEditor_DrawGrid,
            MeshEditorBilinear = configuration.MeshEditor_Bilinear,
            MeshEditorWireframe = configuration.MeshEditor_Wireframe,
            MeshEditorAlphaTest = configuration.MeshEditor_AlphaTest,
            Rendering3DBackend = configuration.Rendering3D_Backend,
            Rendering3DFontName = configuration.Rendering3D_FontName,
            Rendering3DFontSize = configuration.Rendering3D_FontSize,
            Rendering3DFontIsBold = configuration.Rendering3D_FontIsBold,
            Rendering3DDrawFontOverlays = configuration.Rendering3D_DrawFontOverlays,
            RenderingItemNavigationSpeedMouseWheelZoom = configuration.RenderingItem_NavigationSpeedMouseWheelZoom,
            RenderingItemNavigationSpeedMouseZoom = configuration.RenderingItem_NavigationSpeedMouseZoom,
            RenderingItemNavigationSpeedMouseTranslate = configuration.RenderingItem_NavigationSpeedMouseTranslate,
            RenderingItemNavigationSpeedMouseRotate = configuration.RenderingItem_NavigationSpeedMouseRotate,
            RenderingItemFieldOfView = configuration.RenderingItem_FieldOfView,
            RenderingItemShowDebugInfo = configuration.RenderingItem_ShowDebugInfo,
            RenderingItemAntialias = configuration.RenderingItem_Antialias,
            RenderingItemAnimate = configuration.RenderingItem_Animate,
            GizmoStaticSize = configuration.GizmoStatic_Size,
            GizmoStaticTranslationConeSize = configuration.GizmoStatic_TranslationConeSize,
            GizmoStaticCenterCubeSize = configuration.GizmoStatic_CenterCubeSize,
            GizmoStaticScaleCubeSize = configuration.GizmoStatic_ScaleCubeSize,
            GizmoStaticLineThickness = configuration.GizmoStatic_LineThickness,
            GizmoSkeletonSize = configuration.GizmoSkeleton_Size,
            GizmoSkeletonTranslationConeSize = configuration.GizmoSkeleton_TranslationConeSize,
            GizmoSkeletonCenterCubeSize = configuration.GizmoSkeleton_CenterCubeSize,
            GizmoSkeletonScaleCubeSize = configuration.GizmoSkeleton_ScaleCubeSize,
            GizmoSkeletonLineThickness = configuration.GizmoSkeleton_LineThickness,
            GizmoAnimationEditorSize = configuration.GizmoAnimationEditor_Size,
            GizmoAnimationEditorTranslationConeSize = configuration.GizmoAnimationEditor_TranslationConeSize,
            GizmoAnimationEditorCenterCubeSize = configuration.GizmoAnimationEditor_CenterCubeSize,
            GizmoAnimationEditorScaleCubeSize = configuration.GizmoAnimationEditor_ScaleCubeSize,
            GizmoAnimationEditorLineThickness = configuration.GizmoAnimationEditor_LineThickness,
            GizmoArrowsFollowObject = configuration.Gizmo_ArrowsFollowObject,
            GeometryIOLastUsedGeometryImportPresetName = configuration.GeometryIO_LastUsedGeometryImportPresetName,
            GeometryIOLastUsedGeometryExportPresetName = configuration.GeometryIO_LastUsedGeometryExportPresetName,
            GeometryIOLastUsedAnimationPresetName = configuration.GeometryIO_LastUsedAnimationPresetName,
            AnimationEditorSoundPreviewType = configuration.AnimationEditor_SoundPreviewType.ToString(),
            RenderingItemBackgroundColor = new WadToolColor(color.X, color.Y, color.Z, color.W),
            Windows = windows
        };
    }

    /// <summary>Puts the settings into a configuration.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="target">The configuration that takes every value; a window that the settings have no entry for keeps its place and size.</param>
    public static void ToConfiguration(WadToolSettings settings, Configuration target)
    {
        target.Log_MinLevel = ParseLogLevel(settings.LogMinLevel);
        target.Log_WriteToFile = settings.LogWriteToFile;
        target.Log_ArchiveN = settings.LogArchiveCount;
        target.Tool_AllowTRNGDecryption = settings.AllowWadDecryption;
        target.Tool_MakeEmptyWadAtStartup = settings.MakeEmptyWadAtStartup;
        target.Tool_AutoConsolidateTexturesOnCopy = settings.AutoConsolidateTexturesOnCopy;
        target.Tool_ReferenceProject = settings.ReferenceProject;
        target.UI_ColorTheme = settings.ColorThemeId;
        target.AnimationEditor_UndoDepth = settings.AnimationEditorUndoDepth;
        target.AnimationEditor_RewindAfterChainPlayback = settings.AnimationEditorRewindAfterChainPlayback;
        target.AnimationEditor_ScrollGrid = settings.AnimationEditorScrollGrid;
        target.AnimationEditor_RecoverGridAfterPositionChange = settings.AnimationEditorRecoverGridAfterPositionChange;
        target.AnimationEditor_ShowGrid = settings.AnimationEditorShowGrid;
        target.AnimationEditor_ShowCollisionBox = settings.AnimationEditorShowCollisionBox;
        target.AnimationEditor_ShowGizmo = settings.AnimationEditorShowGizmo;
        target.AnimationEditor_SmoothAnimation = settings.AnimationEditorSmoothAnimation;
        target.AnimationEditor_ChainPlayback = settings.AnimationEditorChainPlayback;
        target.AnimationEditor_SoundPreview = settings.AnimationEditorSoundPreview;
        target.AnimationEditor_ClampStateChangeValues = settings.AnimationEditorClampStateChangeValues;
        target.AnimationEditor_ShowSkin = settings.AnimationEditorShowSkin;
        target.AnimationEditor_DockLayout = settings.AnimationEditorDockLayout;
        target.AnimationEditor_DockLayoutVersion = settings.AnimationEditorDockLayoutVersion;
        target.MeshEditor_MouseWheelMovesTheTextureInsteadOfZooming = settings.MeshEditorMouseWheelMovesTheTextureInsteadOfZooming;
        target.MeshEditor_DrawGrid = settings.MeshEditorDrawGrid;
        target.MeshEditor_Bilinear = settings.MeshEditorBilinear;
        target.MeshEditor_Wireframe = settings.MeshEditorWireframe;
        target.MeshEditor_AlphaTest = settings.MeshEditorAlphaTest;
        target.Rendering3D_Backend = settings.Rendering3DBackend;
        target.Rendering3D_FontName = settings.Rendering3DFontName;
        target.Rendering3D_FontSize = settings.Rendering3DFontSize;
        target.Rendering3D_FontIsBold = settings.Rendering3DFontIsBold;
        target.Rendering3D_DrawFontOverlays = settings.Rendering3DDrawFontOverlays;
        target.RenderingItem_NavigationSpeedMouseWheelZoom = settings.RenderingItemNavigationSpeedMouseWheelZoom;
        target.RenderingItem_NavigationSpeedMouseZoom = settings.RenderingItemNavigationSpeedMouseZoom;
        target.RenderingItem_NavigationSpeedMouseTranslate = settings.RenderingItemNavigationSpeedMouseTranslate;
        target.RenderingItem_NavigationSpeedMouseRotate = settings.RenderingItemNavigationSpeedMouseRotate;
        target.RenderingItem_FieldOfView = settings.RenderingItemFieldOfView;
        target.RenderingItem_ShowDebugInfo = settings.RenderingItemShowDebugInfo;
        target.RenderingItem_Antialias = settings.RenderingItemAntialias;
        target.RenderingItem_Animate = settings.RenderingItemAnimate;
        target.GizmoStatic_Size = settings.GizmoStaticSize;
        target.GizmoStatic_TranslationConeSize = settings.GizmoStaticTranslationConeSize;
        target.GizmoStatic_CenterCubeSize = settings.GizmoStaticCenterCubeSize;
        target.GizmoStatic_ScaleCubeSize = settings.GizmoStaticScaleCubeSize;
        target.GizmoStatic_LineThickness = settings.GizmoStaticLineThickness;
        target.GizmoSkeleton_Size = settings.GizmoSkeletonSize;
        target.GizmoSkeleton_TranslationConeSize = settings.GizmoSkeletonTranslationConeSize;
        target.GizmoSkeleton_CenterCubeSize = settings.GizmoSkeletonCenterCubeSize;
        target.GizmoSkeleton_ScaleCubeSize = settings.GizmoSkeletonScaleCubeSize;
        target.GizmoSkeleton_LineThickness = settings.GizmoSkeletonLineThickness;
        target.GizmoAnimationEditor_Size = settings.GizmoAnimationEditorSize;
        target.GizmoAnimationEditor_TranslationConeSize = settings.GizmoAnimationEditorTranslationConeSize;
        target.GizmoAnimationEditor_CenterCubeSize = settings.GizmoAnimationEditorCenterCubeSize;
        target.GizmoAnimationEditor_ScaleCubeSize = settings.GizmoAnimationEditorScaleCubeSize;
        target.GizmoAnimationEditor_LineThickness = settings.GizmoAnimationEditorLineThickness;
        target.Gizmo_ArrowsFollowObject = settings.GizmoArrowsFollowObject;
        target.GeometryIO_LastUsedGeometryImportPresetName = settings.GeometryIOLastUsedGeometryImportPresetName;
        target.GeometryIO_LastUsedGeometryExportPresetName = settings.GeometryIOLastUsedGeometryExportPresetName;
        target.GeometryIO_LastUsedAnimationPresetName = settings.GeometryIOLastUsedAnimationPresetName;
        target.AnimationEditor_SoundPreviewType = Enum.TryParse(settings.AnimationEditorSoundPreviewType, ignoreCase: true, out SoundPreviewType type) && Enum.IsDefined(type) ? type : SoundPreviewType.Land;
        target.RenderingItem_BackgroundColor = new Vector4(settings.RenderingItemBackgroundColor.R, settings.RenderingItemBackgroundColor.G, settings.RenderingItemBackgroundColor.B, settings.RenderingItemBackgroundColor.A);

        foreach (var window in s_windows)
        {
            if (settings.Windows.TryGetValue(window.Key, out var placement) && placement is not null)
                window.Write(target, placement);
        }
    }

    private static LogLevel ParseLogLevel(string? name)
    {
        try
        {
            return LogLevel.FromString(name);
        }
        catch (ArgumentException)
        {
            return LogLevel.Debug;
        }
    }

    private static List<WindowAccessors> FindWindows()
    {
        const string Prefix = "Window_";
        const string SizeSuffix = "_Size";

        var type = typeof(Configuration);
        var found = new List<WindowAccessors>();

        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!property.Name.StartsWith(Prefix, StringComparison.Ordinal) || !property.Name.EndsWith(SizeSuffix, StringComparison.Ordinal))
                continue;

            string key = property.Name[Prefix.Length..^SizeSuffix.Length];
            var position = type.GetProperty(Prefix + key + "_Position");
            var maximized = type.GetProperty(Prefix + key + "_Maximized");

            if (position is not null && maximized is not null)
                found.Add(new WindowAccessors(key, position, property, maximized));
        }

        return found;
    }

    // The window helper of the shared library reads and writes these properties by name; the position (-1, -1) is the value of a window that never closed.
    private sealed record WindowAccessors(string Key, PropertyInfo PositionProperty, PropertyInfo SizeProperty, PropertyInfo MaximizedProperty)
    {
        public WadToolWindowPlacement Read(Configuration configuration)
        {
            var position = PositionProperty.GetValue(configuration) is Point point ? point : new Point(-1);
            var size = SizeProperty.GetValue(configuration) is Size value ? value : default;
            bool hasPosition = position.X != -1 || position.Y != -1;

            return new WadToolWindowPlacement(hasPosition ? position.X : null, hasPosition ? position.Y : null, size.Width, size.Height, MaximizedProperty.GetValue(configuration) is true);
        }

        public void Write(Configuration configuration, WadToolWindowPlacement placement)
        {
            PositionProperty.SetValue(configuration, placement.Left is { } left && placement.Top is { } top ? new Point(left, top) : new Point(-1));
            MaximizedProperty.SetValue(configuration, placement.IsMaximized);

            if (placement.Width > 0 && placement.Height > 0)
                SizeProperty.SetValue(configuration, new Size(placement.Width, placement.Height));
        }
    }
}
