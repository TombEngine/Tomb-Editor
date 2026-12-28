#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace TombEditor.Features.Dialogs.LevelSettings;

/// <summary>
/// Closes a pop-up window at a click on a window of the program that an open dialog blocks. Windows does not activate a blocked window, so the pop-up keeps the focus at such a click and does not
/// hear of it.
/// </summary>
internal static class BlockedWindowClicks
{
    private const int SetCursorMessage = 0x0020;
    private const short BlockedHitTest = -2;

    // The presses of the left, the right, the middle and the extra buttons.
    private static readonly int[] s_presses = [0x0201, 0x0204, 0x0207, 0x020B];

    /// <summary>Closes a window at a click on a blocked window, until it is closed.</summary>
    /// <param name="popup">The window, before it is shown.</param>
    public static void CloseOnClick(Window popup)
    {
        List<HwndSource> sources = [.. Application.Current.Windows.OfType<Window>()
            .Where(window => window != popup)
            .Select(PresentationSource.FromVisual)
            .OfType<HwndSource>()];

        foreach (HwndSource source in sources)
            source.AddHook(HandleMessage);

        popup.Closed += (_, _) =>
        {
            foreach (HwndSource source in sources)
                source.RemoveHook(HandleMessage);
        };

        // A blocked window gets no mouse message but this one, which names the press in its high word.
        nint HandleMessage(nint window, int message, nint wordParameter, nint longParameter, ref bool isHandled)
        {
            if (message == SetCursorMessage && (short)(longParameter & 0xFFFF) == BlockedHitTest && s_presses.Contains((int)((longParameter >> 16) & 0xFFFF)))
                popup.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(popup.Close));

            return 0;
        }
    }
}
