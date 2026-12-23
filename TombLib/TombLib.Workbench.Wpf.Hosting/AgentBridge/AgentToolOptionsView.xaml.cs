using System.Windows.Controls;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// The agent settings of one tool, the same control in every tool: the switch, the mode and Advanced. The Options window of a tool shows it beside the
/// <see cref="AgentSetupView"/>, and the AI agents page of TombIDE once per tool. Its data context is an <see cref="AgentToolOptionsViewModel"/>.
/// </summary>
public partial class AgentToolOptionsView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AgentToolOptionsView"/> class.
    /// </summary>
    public AgentToolOptionsView()
        => InitializeComponent();
}
