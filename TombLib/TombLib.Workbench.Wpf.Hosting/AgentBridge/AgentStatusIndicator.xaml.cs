using System.Windows.Controls;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// The status of the agents of a tool in its main window, with the Stop button: shown only while an agent is connected. Its data context is an
/// <see cref="AgentStatusViewModel"/>.
/// </summary>
public partial class AgentStatusIndicator : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AgentStatusIndicator"/> class.
    /// </summary>
    public AgentStatusIndicator()
        => InitializeComponent();
}
