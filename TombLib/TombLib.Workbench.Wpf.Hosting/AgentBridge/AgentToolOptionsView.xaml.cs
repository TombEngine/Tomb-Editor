using System.Windows.Controls;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// The agent settings of one tool in its Options window. Its data context is an <see cref="AgentToolOptionsViewModel"/>.
/// </summary>
public partial class AgentToolOptionsView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AgentToolOptionsView"/> class.
    /// </summary>
    public AgentToolOptionsView()
        => InitializeComponent();
}
