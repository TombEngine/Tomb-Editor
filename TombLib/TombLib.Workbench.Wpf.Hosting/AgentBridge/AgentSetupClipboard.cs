using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using TombLib.Workbench.AgentBridge;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// Puts the setup of the agents for the whole suite on the clipboard: the configuration entries of every tool, naming the executables of the folder this program runs from.
/// </summary>
public static class AgentSetupClipboard
{
    private const int Attempts = 3;

    /// <summary>
    /// Writes the setup text of every tool of the suite.
    /// </summary>
    /// <returns>The text, for the executables of the folder this program runs from.</returns>
    public static string CreateText()
        => AgentSuiteSetup.Create(AppContext.BaseDirectory, AgentTools.All);

    /// <summary>
    /// Puts a text on the clipboard.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when the clipboard holds the text; <see langword="false"/> when another program kept the clipboard open on every attempt.</returns>
    public static bool TryCopy(string text)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                Clipboard.SetText(text);

                return true;
            }
            catch (ExternalException) when (attempt < Attempts)
            {
                // Another program holds the clipboard for a moment.
                Thread.Sleep(50);
            }
            catch (ExternalException)
            {
                return false;
            }
        }
    }
}
