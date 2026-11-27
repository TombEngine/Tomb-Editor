#nullable enable

using Nickelony.Toolkit.Dialogs;
using TombLib.WPF.Dialogs;

namespace WadTool.Features.Dialogs;

/// <summary>Registers the views of the dialogs of Wad Tool, with the size that each window needs.</summary>
public static class WadToolDialogs
{
    /// <summary>Adds the dialogs of the application to a catalog.</summary>
    /// <param name="catalog">The catalog that the dialog service finds its views in.</param>
    public static void Register(DialogCatalog catalog)
    {
        _ = catalog
            .Add<AnimEditor.AnimationEditorWindowViewModel, AnimEditor.AnimationEditorWindow>(new DialogOptions { CanResize = true, MinWidth = 1055.0, MinHeight = 834.0 })
            .Add<AnimationFixer.AnimationFixerWindowViewModel, AnimationFixer.AnimationFixerWindow>()
            .Add<AnimCommandsEditor.AnimCommandsEditorWindowViewModel, AnimCommandsEditor.AnimCommandsEditorWindow>(new DialogOptions { CanResize = true, MinWidth = 381.0, MinHeight = 382.0 })
            .Add<BlendCurveEditor.BlendCurveEditorWindowViewModel, BlendCurveEditor.BlendCurveEditorWindow>()
            .Add<LuaProperties.LuaPropertiesWindowViewModel, LuaProperties.LuaPropertiesWindow>(new DialogOptions { CanResize = true, MinWidth = 640.0, MinHeight = 523.0 })
            .Add<MeshEditor.MeshEditorWindowViewModel, MeshEditor.MeshEditorWindow>(new DialogOptions { CanResize = true, MinWidth = 1017.0, MinHeight = 646.0 })
            .Add<NewWad2.NewWad2WindowViewModel, NewWad2.NewWad2Window>()
            .Add<Options.OptionsWindowViewModel, Options.OptionsWindow>(new DialogOptions { CanResize = true, MinWidth = 643.0, MinHeight = 615.0 })
            .Add<ReplaceAnimCommands.ReplaceAnimCommandsWindowViewModel, ReplaceAnimCommands.ReplaceAnimCommandsWindow>(new DialogOptions { CanResize = true, MinHeight = 460.0 })
            .Add<SelectSlot.SelectSlotWindowViewModel, SelectSlot.SelectSlotWindow>(new DialogOptions { CanResize = true, MinWidth = 422.0, MinHeight = 473.0 })
            .Add<SkeletonEditor.SkeletonEditorWindowViewModel, SkeletonEditor.SkeletonEditorWindow>(new DialogOptions { CanResize = true, MinWidth = 820.0, MinHeight = 700.0 })
            .Add<SpriteSequenceEditor.SpriteSequenceEditorWindowViewModel, SpriteSequenceEditor.SpriteSequenceEditorWindow>(new DialogOptions { CanResize = true, MinWidth = 940.0, MinHeight = 640.0 })
            .Add<StateChangesEditor.StateChangesEditorWindowViewModel, StateChangesEditor.StateChangesEditorWindow>(new DialogOptions { CanResize = true, MinWidth = 596.0, MinHeight = 299.0 })
            .Add<StaticEditor.StaticEditorWindowViewModel, StaticEditor.StaticEditorWindow>(new DialogOptions { CanResize = true, MinWidth = 900.0, MinHeight = 765.0 });
    }
}
