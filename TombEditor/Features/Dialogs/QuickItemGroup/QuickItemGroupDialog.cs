#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Windows;
using TombEditor.Commands;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.QuickItemGroup;

/// <summary>Copies the script line of an item group to the clipboard.</summary>
internal static class QuickItemGroupDialog
{
    /// <summary>
    /// Makes an item group of the items of the selected group. When it has fewer than two, the user chooses a slot in the window, and the group gets every item of the level that has it. A game
    /// without item groups is refused with a message.
    /// </summary>
    /// <param name="args">The arguments of the command.</param>
    public static void Make(CommandArgs args)
    {
        Editor editor = args.Editor;

        if (!InteractiveChecks.IsSupported(editor, editor.Level.Settings.Engine.Objects.HasItemGroups, "Item grouping"))
            return;

        List<ItemInstance> items = editor.SelectedObject is ObjectGroup group ? [.. group.OfType<ItemInstance>()] : [];

        if (items.Count <= 1)
        {
            var viewModel = new QuickItemGroupWindowViewModel(editor);

            DialogHost.Show(viewModel, args.Window);

            if (viewModel.DialogResult != true || viewModel.SelectedValue is not { } slot)
                return;

            items.AddRange(editor.Level.GetAllObjects().OfType<ItemInstance>().Where(item => item switch
            {
                StaticInstance staticMesh => slot is WadStaticId id && staticMesh.WadObjectId == id,
                MoveableInstance moveable => slot is WadMoveableId id && moveable.WadObjectId == id,
                _ => false
            }));
        }

        if (items.Count == 0)
        {
            editor.SendMessage("No items were selected. Itemgroup was not created.", PopupType.Warning);
            return;
        }

        if (ClipboardHelper.TryCopyText(editor, $";Itemgroup of {items.Count} objects\nItemGroup= 1{string.Concat(items.Select(static item => $",{item.ScriptId}"))}"))
            editor.SendMessage("Itemgroup copied into clipboard.", PopupType.Info);
    }
}
