#nullable enable

using Nickelony.Toolkit.Dialogs;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.WPF.Dialogs;

namespace WadTool.Features.Dialogs;

/// <summary>Registers the views of the dialogs of Wad Tool, with the size that each window needs.</summary>
public static class WadToolDialogCatalog
{
    /// <summary>Adds the dialogs of the application to a catalog.</summary>
    /// <param name="catalog">The catalog that the dialog service finds its views in.</param>
    public static void Register(DialogCatalog catalog)
    {
        _ = catalog.AddExtensionDialogs()
            .Add<AnimEditor.AnimationEditorWindowViewModel, AnimEditor.AnimationEditorWindow>(new DialogOptions { CanResize = true, MinWidth = 906.0, MinHeight = 600.0 })
            .Add<AnimationFixer.AnimationFixerWindowViewModel, AnimationFixer.AnimationFixerWindow>()
            .Add<AnimCommandsEditor.AnimCommandsEditorWindowViewModel, AnimCommandsEditor.AnimCommandsEditorWindow>(new DialogOptions { CanResize = true, MinWidth = 397.0, MinHeight = 420.0 })
            .Add<BlendCurveEditor.BlendCurveEditorWindowViewModel, BlendCurveEditor.BlendCurveEditorWindow>()
            .Add<ExportModel.ExportModelWindowViewModel, ExportModel.ExportModelWindow>()
            .Add<ResizeModel.ResizeModelWindowViewModel, ResizeModel.ResizeModelWindow>()
            .Add<LuaProperties.LuaPropertiesWindowViewModel, LuaProperties.LuaPropertiesWindow>(new DialogOptions { CanResize = true, MinWidth = 500.0, MinHeight = 350.0 })
            .Add<MeshEditor.MeshEditorWindowViewModel, MeshEditor.MeshEditorWindow>(new DialogOptions { CanResize = true, MinWidth = 1000.0, MinHeight = 640.0 })
            .Add<NewWad2.NewWad2WindowViewModel, NewWad2.NewWad2Window>()
            .Add<Options.OptionsWindowViewModel, Options.OptionsWindow>(new DialogOptions { CanResize = true, MinWidth = 520.0, MinHeight = 420.0 })
            .Add<ReplaceAnimCommands.ReplaceAnimCommandsWindowViewModel, ReplaceAnimCommands.ReplaceAnimCommandsWindow>(new DialogOptions { CanResize = true, MinWidth = 811.0, MinHeight = 400.0 })
            .Add<SelectSlot.SelectSlotWindowViewModel, SelectSlot.SelectSlotWindow>(new DialogOptions { CanResize = true, MinWidth = 300.0, MinHeight = 280.0 })
            .Add<SkeletonEditor.SkeletonEditorWindowViewModel, SkeletonEditor.SkeletonEditorWindow>(new DialogOptions { CanResize = true, MinWidth = 700.0, MinHeight = 500.0 })
            .Add<SpriteSequenceEditor.SpriteSequenceEditorWindowViewModel, SpriteSequenceEditor.SpriteSequenceEditorWindow>(new DialogOptions { CanResize = true, MinWidth = 560.0, MinHeight = 420.0 })
            .Add<StateChangesEditor.StateChangesEditorWindowViewModel, StateChangesEditor.StateChangesEditorWindow>(new DialogOptions { CanResize = true, MinWidth = 596.0, MinHeight = 260.0 })
            .Add<StaticEditor.StaticEditorWindowViewModel, StaticEditor.StaticEditorWindow>(new DialogOptions { CanResize = true, MinWidth = 700.0, MinHeight = 500.0 });
    }
}
