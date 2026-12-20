using System.Windows.Controls;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// The AI agents page: every tool of the suite with its switch and auto mode, the one Copy agent setup, and the commands of the tool that shows it. Its data context is an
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
