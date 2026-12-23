using System.Windows.Controls.Primitives;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// The status of the agents of a tool, with the Stop button: an item of the status bar of its main window that is shown only while an agent is connected. Its data context is an
/// <see cref="AgentStatusViewModel"/>; without one it stays hidden.
/// </summary>
public partial class AgentStatusIndicator : StatusBarItem
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AgentStatusIndicator"/> class.
    /// </summary>
    public AgentStatusIndicator()
        => InitializeComponent();
}
