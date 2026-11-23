using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// Puts text on the clipboard, for <c>AgentBridgeOptions.CopyText</c>.
/// </summary>
public static class WorkbenchClipboard
{
    private const int Attempts = 5;
    private const int WaitMilliseconds = 50;

    /// <summary>
    /// Copies text to the clipboard. Another program may hold the clipboard for a moment, so the call tries again a few times.
    /// </summary>
    /// <param name="text">The text to copy.</param>
    /// <exception cref="COMException">The clipboard stayed locked.</exception>
    public static void SetText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        for (int attempt = 1; ; attempt++)
        {
            try
            {
                Clipboard.SetText(text);

                return;
            }
            catch (COMException) when (attempt < Attempts)
            {
                Thread.Sleep(WaitMilliseconds);
            }
        }
    }
}
