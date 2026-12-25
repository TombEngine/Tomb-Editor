using NLog;
using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace TombLib.WPF;

/// <summary>
/// Puts text on the clipboard of the user. Another program can hold the clipboard for a moment (it is shared, and a clipboard manager looks at it), so a refused copy is tried again a few
/// times before it is reported.
/// </summary>
public static class ClipboardText
{
    private const int Attempts = 5;
    private const int WaitMilliseconds = 50;

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Copies text to the clipboard.
    /// </summary>
    /// <param name="text">The text to copy.</param>
    /// <exception cref="ExternalException">The clipboard stayed held by another program.</exception>
    public static void SetText(string text)
        => Retry(() => Clipboard.SetText(text), WaitMilliseconds);

    /// <summary>
    /// Copies text to the clipboard, or logs that another program held it. For a copy that the user can simply ask for again.
    /// </summary>
    /// <param name="text">The text to copy.</param>
    /// <returns><see langword="true"/> when the clipboard holds the text, <see langword="false"/> when it stayed held by another program.</returns>
    public static bool TrySetText(string text)
        => TryCopy(() => Clipboard.SetText(text), WaitMilliseconds);

    internal static bool TryCopy(Action copy, int waitMilliseconds)
    {
        try
        {
            Retry(copy, waitMilliseconds);

            return true;
        }
        catch (ExternalException exception)
        {
            s_logger.Warn(exception, "The clipboard was held by another program, so the text was not copied.");

            return false;
        }
    }

    // Runs a copy again while the clipboard is held. Any other failure is not a held clipboard and goes to the caller at once.
    internal static void Retry(Action copy, int waitMilliseconds)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                copy();

                return;
            }
            catch (ExternalException) when (attempt < Attempts)
            {
                Thread.Sleep(waitMilliseconds);
            }
        }
    }
}
