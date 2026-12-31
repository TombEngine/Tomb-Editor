#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Windows;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Features.Dialogs.QuickItemGroup;

/// <summary>Copies the script line of an item group to the clipboard.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="windows">Makes and shows the window.</param>
internal sealed class QuickItemGroupDialog(LevelSession session, ISelectionService selection, INotificationService notifications, LevelWindows windows)
{
    /// <summary>
    /// Makes an item group of the items of the selected group. When it has fewer than two, the user chooses a slot in the window, and the group gets every item of the level that has it. A game
    /// without item groups is refused with a message.
    /// </summary>
    /// <param name="owner">The window that owns the dialog.</param>
    /// <returns><see langword="false"/> when it did nothing.</returns>
    public bool Make(IWindowOwner? owner)
    {
        if (!InteractiveChecks.IsSupported(notifications, session.Level.Settings.Engine.Objects.HasItemGroups, "Item grouping"))
            return false;

        List<ItemInstance> items = selection.Object is ObjectGroup group ? [.. group.OfType<ItemInstance>()] : [];

        if (items.Count <= 1)
        {
            QuickItemGroupWindowViewModel viewModel = windows.Create<QuickItemGroupWindowViewModel>();

            if (!windows.Show(viewModel, owner) || viewModel.SelectedValue is not { } slot)
                return false;

            items.AddRange(session.Level.GetAllObjects().OfType<ItemInstance>().Where(item => item switch
            {
                StaticInstance staticMesh => slot is WadStaticId id && staticMesh.WadObjectId == id,
                MoveableInstance moveable => slot is WadMoveableId id && moveable.WadObjectId == id,
                _ => false
            }));
        }

        if (items.Count == 0)
        {
            notifications.Refuse("No items were selected. Itemgroup was not created.", PopupType.Warning);
            return false;
        }

        if (!ClipboardHelper.TryCopyText(notifications, $";Itemgroup of {items.Count} objects\nItemGroup= 1{string.Concat(items.Select(static item => $",{item.ScriptId}"))}"))
            return false;

        notifications.NotifyOrClear("Itemgroup copied into clipboard.", PopupType.Info);

        return true;
    }
}
