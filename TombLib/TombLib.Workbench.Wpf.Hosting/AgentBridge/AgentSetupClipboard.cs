using System;
using TombLib.Workbench.AgentBridge;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// The setup of the agents for the whole suite, as the clipboard gets it: the configuration entries of every tool, naming the executables of the folder this program runs from.
/// </summary>
public static class AgentSetupClipboard
{
    /// <summary>
    /// Writes the setup text of every tool of the suite.
    /// </summary>
    /// <returns>The text, for the executables of the folder this program runs from.</returns>
    public static string CreateText()
        => AgentSuiteSetup.Create(AppContext.BaseDirectory, AgentTools.All);
}
