using System.Windows.Controls;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// The AI agents page: the one Copy agent setup, and every tool of the suite with the same control as in its own options. Its data context is an
/// <see cref="AgentSuiteViewModel"/>.
/// </summary>
public partial class AgentSuiteView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AgentSuiteView"/> class.
    /// </summary>
    public AgentSuiteView()
        => InitializeComponent();
}
