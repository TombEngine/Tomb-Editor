#nullable enable

using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace TombLib.WPF.Input;

/// <summary>
/// Makes a held Enter count once. A quick pick, such as the command palette, closes on the first Enter and can open a dialog; the repeats of the held key would go to that dialog and press its
/// default button, which nobody asked for.
/// </summary>
public static class EnterOnce
{
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;
    private const int VkReturn = 0x0D;

    // Bit 30 of a key message: the key was down before it, so the message is a repeat.
    private const long WasDown = 1L << 30;

    private static bool s_isWaiting;

    /// <summary>After Enter was pressed in an element, its repeats reach no window of the thread until the key comes up.</summary>
    /// <param name="element">The element, which sees the key before the controls in it.</param>
    public static void Attach(UIElement element)
        => element.PreviewKeyDown += HandlePreviewKeyDown;

    private static void HandlePreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not Key.Enter || s_isWaiting)
            return;

        s_isWaiting = true;
        ComponentDispatcher.ThreadFilterMessage += HandleMessage;
    }

    private static void HandleMessage(ref MSG message, ref bool handled)
    {
        if (message.message is not (WmKeyDown or WmKeyUp or WmSysKeyDown or WmSysKeyUp) || message.wParam != VkReturn)
            return;

        if (message.message is WmKeyDown or WmSysKeyDown && (message.lParam & WasDown) != 0)
        {
            handled = true;

            return;
        }

        // The key came up, or it did so while another program had the keyboard and is pressed again.
        s_isWaiting = false;
        ComponentDispatcher.ThreadFilterMessage -= HandleMessage;
    }
}
