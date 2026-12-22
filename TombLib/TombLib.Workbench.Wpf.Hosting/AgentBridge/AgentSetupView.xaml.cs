using System.Windows.Controls;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// The Copy agent setup button of the suite, with the message of the last copy. Its data context is an <see cref="AgentToolOptionsViewModel"/>.
/// </summary>
public partial class AgentSetupView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AgentSetupView"/> class.
    /// </summary>
    public AgentSetupView()
        => InitializeComponent();
}
