#nullable enable

using TombEditor.Composition;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;

namespace TombEditor.Features.Dialogs.Transform;

/// <summary>Opens the window in which the user moves, turns and scales an object with numbers.</summary>
/// <param name="selection">The selection of the user.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="windows">Makes and shows the window.</param>
internal sealed class TransformDialog(ISelectionService selection, INotificationService notifications, LevelWindows windows)
{
    /// <summary>Lets the user edit the selected object. The window announces every change of the object itself.</summary>
    /// <param name="owner">The window that owns the dialog.</param>
    /// <returns><see langword="false"/> when it did nothing.</returns>
    public bool EditSelected(IWindowOwner? owner)
    {
        if (selection.Object is not PositionBasedObjectInstance selected)
        {
            notifications.Refuse("Select a position-based object first.", PopupType.Warning);
            return false;
        }

        return windows.Show(windows.Create<TransformWindowViewModel>(selected), owner);
    }
}
