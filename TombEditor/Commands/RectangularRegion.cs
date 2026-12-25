#nullable enable

using TombEditor.Notifications;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Commands;

/// <summary>
/// The check of the operations that only work on a rectangle of sectors (a copy, a trigger, a portal, a new room), for a selection or an agent argument that can be any shape.
/// </summary>
public static class RectangularRegion
{
    /// <summary>
    /// Gives the rectangle of a region, or refuses the operation when the region is not a whole rectangle.
    /// </summary>
    /// <param name="region">The sectors.</param>
    /// <param name="operation">What the operation does, as the start of the refusal, for example "Copying sectors".</param>
    /// <returns>The rectangle.</returns>
    /// <exception cref="CommandRefusedException">The region is not a whole rectangle.</exception>
    public static RectangleInt2 Require(SectorRegion region, string operation)
    {
        if (!region.TryGetRectangle(out RectangleInt2 rectangle))
            throw new CommandRefusedException(RefusalOf(operation), PopupType.Info);

        return rectangle;
    }

    /// <summary>
    /// Gives the rectangle of a region, or shows the refusal of <see cref="Require"/> as a toast when the region is not a whole rectangle. This is the check of an interactive command that has no core.
    /// </summary>
    /// <param name="notifications">Shows the toast.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="operation">What the operation does, as the start of the refusal.</param>
    /// <param name="rectangle">The rectangle, or the bounds of the region when it is not a whole rectangle.</param>
    /// <returns><see langword="true"/> when the region is a whole rectangle.</returns>
    public static bool TryRequire(INotificationService notifications, SectorRegion region, string operation, out RectangleInt2 rectangle)
    {
        if (region.TryGetRectangle(out rectangle))
            return true;

        notifications.NotifyOrClear(RefusalOf(operation), PopupType.Info);
        return false;
    }

    /// <summary>Gives the rectangle of a region, or shows the refusal as a toast.</summary>
    /// <param name="editor">The editor that shows the toast.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="operation">What the operation does, as the start of the refusal.</param>
    /// <param name="rectangle">The rectangle, or the bounds of the region when it is not a whole rectangle.</param>
    /// <returns><see langword="true"/> when the region is a whole rectangle.</returns>
    public static bool TryRequire(Editor editor, SectorRegion region, string operation, out RectangleInt2 rectangle)
        => TryRequire(editor.Service<INotificationService>(), region, operation, out rectangle);

    private static string RefusalOf(string operation)
        => $"{operation} needs a rectangle of sectors, not a selection of another shape.";
}
