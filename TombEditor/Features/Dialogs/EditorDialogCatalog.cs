#nullable enable

using Nickelony.Toolkit.Dialogs;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs;

/// <summary>Registers the views of the dialogs of Tomb Editor, with the size that each window needs.</summary>
public static class EditorDialogCatalog
{
    /// <summary>Adds the dialogs of the application to a catalog.</summary>
    /// <param name="catalog">The catalog that the dialog service finds its views in.</param>
    public static void Register(DialogCatalog catalog)
    {
        _ = catalog.AddExtensionDialogs()
            .Add<BumpMaps.BumpMapsWindowViewModel, BumpMaps.BumpMapsWindow>(new DialogOptions { CanResize = true, MinWidth = 380.0, MinHeight = 420.0 })
            .Add<Camera.CameraWindowViewModel, Camera.CameraWindow>()
            .Add<ChooseRoom.ChooseRoomWindowViewModel, ChooseRoom.ChooseRoomWindow>(new DialogOptions { CanResize = true, MinWidth = 280.0, MinHeight = 240.0 })
            .Add<EventSetEditor.EventSetEditorWindowViewModel, EventSetEditor.EventSetEditorWindow>(new DialogOptions { CanResize = true, MinWidth = 930.0, MinHeight = 460.0 })
            .Add<FindTextures.FindTexturesWindowViewModel, FindTextures.FindTexturesWindow>(new DialogOptions { CanResize = true, MinWidth = 330.0, MinHeight = 400.0 })
            .Add<FlybyCamera.FlybyCameraWindowViewModel, FlybyCamera.FlybyCameraWindow>()
            .Add<FootStepSounds.FootStepSoundsWindowViewModel, FootStepSounds.FootStepSoundsWindow>(new DialogOptions { CanResize = true, MinWidth = 380.0, MinHeight = 420.0 })
            .Add<ImportedGeometryEditor.ImportedGeometryWindowViewModel, ImportedGeometryEditor.ImportedGeometryWindow>(new DialogOptions { CanResize = true, MinWidth = 820.0, MinHeight = 488.0 })
            .Add<ImportPrj.ImportPrjWindowViewModel, ImportPrj.ImportPrjWindow>()
            .Add<KeyboardLayout.KeyboardLayoutWindowViewModel, KeyboardLayout.KeyboardLayoutWindow>(new DialogOptions { CanResize = true, MinWidth = 540.0, MinHeight = 420.0 })
            .Add<LevelSettings.LevelSettingsWindowViewModel, LevelSettings.LevelSettingsWindow>(new DialogOptions { CanResize = true, MinWidth = 960.0, MinHeight = 540.0 })
            .Add<Memo.MemoWindowViewModel, Memo.MemoWindow>(new DialogOptions { CanResize = true, MinWidth = 320.0, MinHeight = 250.0 })
            .Add<Moveable.MoveableWindowViewModel, Moveable.MoveableWindow>()
            .Add<Operation.OperationDialogWindowViewModel, Operation.OperationDialogWindow>(new DialogOptions { CanResize = true, MinWidth = 480.0, MinHeight = 320.0 })
            .Add<Options.OptionsWindowViewModel, Options.OptionsWindow>(new DialogOptions { CanResize = true, MinWidth = 640.0, MinHeight = 420.0 })
            .Add<Portal.PortalWindowViewModel, Portal.PortalWindow>()
            .Add<QuickItemGroup.QuickItemGroupWindowViewModel, QuickItemGroup.QuickItemGroupWindow>()
            .Add<ReplaceObject.ReplaceObjectWindowViewModel, ReplaceObject.ReplaceObjectWindow>(new DialogOptions { CanResize = true, MinWidth = 600.0, MinHeight = 270.0 })
            .Add<ResizeRoom.ResizeRoomWindowViewModel, ResizeRoom.ResizeRoomWindow>(new DialogOptions { CanResize = true, MinWidth = 540.0, MinHeight = 355.0 })
            .Add<RoomProperties.RoomPropertiesWindowViewModel, RoomProperties.RoomPropertiesWindow>(new DialogOptions { CanResize = true, MinWidth = 320.0, MinHeight = 450.0 })
            .Add<Search.SearchWindowViewModel, Search.SearchWindow>(new DialogOptions { CanResize = true, MinWidth = 420.0, MinHeight = 260.0 })
            .Add<SelectRoomByTags.SelectRoomByTagsWindowViewModel, SelectRoomByTags.SelectRoomByTagsWindow>()
            .Add<Sink.SinkWindowViewModel, Sink.SinkWindow>()
            .Add<SoundSource.SoundSourceWindowViewModel, SoundSource.SoundSourceWindow>(new DialogOptions { CanResize = true, MinWidth = 500.0, MinHeight = 520.0 })
            .Add<Sprite.SpriteWindowViewModel, Sprite.SpriteWindow>(new DialogOptions { CanResize = true, MinWidth = 350.0, MinHeight = 370.0 })
            .Add<Static.StaticWindowViewModel, Static.StaticWindow>()
            .Add<TextureRemap.TextureRemapWindowViewModel, TextureRemap.TextureRemapWindow>(new DialogOptions { CanResize = true, MinWidth = 600.0, MinHeight = 500.0 })
            .Add<ToolBarLayout.ToolBarLayoutWindowViewModel, ToolBarLayout.ToolBarLayoutWindow>(new DialogOptions { CanResize = true, MinWidth = 540.0, MinHeight = 440.0 })
            .Add<Transform.TransformWindowViewModel, Transform.TransformWindow>()
            .Add<Trigger.TriggerWindowViewModel, Trigger.TriggerWindow>(new DialogOptions { CanResize = true, MinWidth = 600.0 });
    }
}
