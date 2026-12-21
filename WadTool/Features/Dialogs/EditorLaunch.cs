#nullable enable

using System.Windows;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Dialogs;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Features.Dialogs.LuaProperties;
using WadTool.Features.Dialogs.MeshEditor;
using WadTool.Features.Dialogs.SkeletonEditor;
using WadTool.Features.Dialogs.SpriteSequenceEditor;
using WadTool.Features.Dialogs.StaticEditor;
using WadTool.Notifications;
using WadTool.Services;

namespace WadTool.Features.Dialogs
{
    /// <summary>Opens the editors of the objects and of the destination wad as modal windows.</summary>
    public static class EditorLaunch
    {
        public static void EditObject(WadToolClass tool, Configuration configuration, IReferenceLevelService referenceLevel, INotificationService notifications, IWindowOwner owner)
        {
            Wad2 wad = tool.GetWad(tool.MainSelection?.WadArea);
            var wadObject = wad?.TryGet(tool.MainSelection?.Id);

            if (wadObject is null || tool.MainSelection?.WadArea == WadArea.Source)
                return;

            if (wad is null)
            {
                notifications.Notify("You must have a wad loaded and an object selected.", PopupType.Error);
                return;
            }

            // Choose behavior
            if (wadObject is WadStatic)
            {
                var staticViewModel = new StaticEditorWindowViewModel(tool, configuration, wad, (WadStatic)wadObject);
                DialogHost.Show(staticViewModel, owner);

                if (staticViewModel.DialogResult != true)
                    return;

                tool.WadChanged(tool.MainSelection.Value.WadArea);
            }
            else if (wadObject is WadMoveable)
            {
                var animViewModel = new AnimationEditorWindowViewModel(tool, configuration, referenceLevel, wad, ((WadMoveable)wadObject).Id);
                DialogHost.Show(animViewModel, owner);

                if (animViewModel.DialogResult != true)
                    return;

                tool.WadChanged(tool.MainSelection.Value.WadArea);
            }
            else if (wadObject is WadSpriteSequence)
            {
                var spriteViewModel = new SpriteSequenceEditorWindowViewModel(tool, wad, (WadSpriteSequence)wadObject);
                DialogHost.Show(spriteViewModel, owner);

                if (spriteViewModel.DialogResult != true)
                    return;

                tool.WadChanged(tool.MainSelection.Value.WadArea);
            }
        }

        public static void EditLuaProperties(WadToolClass tool, INotificationService notifications, IWindowOwner owner, IWadObjectId focusObjectId = null)
        {
            if (tool.DestinationWad is null)
            {
                notifications.Notify("No destination wad is loaded.", PopupType.Info);
                return;
            }

            var luaViewModel = new LuaPropertiesWindowViewModel(tool, tool.DestinationWad, focusObjectId);
            DialogHost.Show(luaViewModel, owner);
        }

        public static void EditSkeleton(WadToolClass tool, Configuration configuration, IWindowOwner owner)
        {
            if (tool.MainSelection?.WadArea == WadArea.Source)
                return;

            Wad2 wad = tool.GetWad(tool.MainSelection.Value.WadArea);
            var moveableId = (WadMoveableId)tool.MainSelection.Value.Id;
            var skeletonViewModel = new SkeletonEditorWindowViewModel(tool, configuration, wad, moveableId);
            DialogHost.Show(skeletonViewModel, owner);

            if (skeletonViewModel.DialogResult != true)
                return;

            tool.WadChanged(WadArea.Destination);
        }

        public static void ShowMeshEditor(WadToolClass tool, Configuration configuration, Window? owner, IWadObjectId? focusObjectId)
        {
            if (tool.DestinationWad is null)
                return;

            var viewModel = new MeshEditorWindowViewModel(tool, configuration, tool.DestinationWad, focusObjectId: focusObjectId);

            DialogHost.Show(viewModel, owner);
        }
    }
}
