#nullable enable

using System;
using System.Collections.Generic;
using TombEditor.Settings;
using TombLib.Workbench.Settings;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Features.AnimatedTextures;

namespace TombEditor.Features.Dialogs;

/// <summary>Names the dialogs of Tomb Editor whose windows open where the user left them.</summary>
internal static class EditorDialogPlaces
{
    // The names in the setting UiStateSettings.WindowPlacements. A dialog that is not here opens over the middle of its owner each time.
    private static readonly Dictionary<Type, string> s_names = new()
    {
        [typeof(AnimatedTexturesWindowViewModel)] = "AnimatedTextures",
        [typeof(BumpMaps.BumpMapsWindowViewModel)] = "BumpMaps",
        [typeof(EventSetEditor.EventSetEditorWindowViewModel)] = "EventSetEditor",
        [typeof(FindTextures.FindTexturesWindowViewModel)] = "FindTextures",
        [typeof(FlybyCamera.FlybyCameraWindowViewModel)] = "FlybyCamera",
        [typeof(FootStepSounds.FootStepSoundsWindowViewModel)] = "FootStepSounds",
        [typeof(ImportedGeometryEditor.ImportedGeometryWindowViewModel)] = "ImportedGeometry",
        [typeof(LevelSettings.LevelSettingsWindowViewModel)] = "LevelSettings",
        [typeof(Memo.MemoWindowViewModel)] = "Memo",
        [typeof(Moveable.MoveableWindowViewModel)] = "Moveable",
        [typeof(Options.OptionsWindowViewModel)] = "Options",
        [typeof(ReplaceObject.ReplaceObjectWindowViewModel)] = "ReplaceObject",
        [typeof(RoomProperties.RoomPropertiesWindowViewModel)] = "RoomProperties",
        [typeof(Search.SearchWindowViewModel)] = "Search",
        [typeof(Sprite.SpriteWindowViewModel)] = "Sprite",
        [typeof(Static.StaticWindowViewModel)] = "Static",
        [typeof(TextureRemap.TextureRemapWindowViewModel)] = "TextureRemap",
        [typeof(Transform.TransformWindowViewModel)] = "Transform",
        [typeof(Trigger.TriggerWindowViewModel)] = "Trigger"
    };

    /// <summary>Gets where the window of a dialog keeps its place.</summary>
    /// <param name="viewModel">The type of the view model of the dialog.</param>
    /// <param name="settings">The settings, which keep the places.</param>
    /// <returns>The place, or <see langword="null"/> for a window that keeps none.</returns>
    public static DialogPlacement? Of(Type viewModel, ISettings settings)
        => s_names.TryGetValue(viewModel, out string? name) ? new DialogPlacement(new SettingsWindowPlacementStore(settings), name) : null;
}
