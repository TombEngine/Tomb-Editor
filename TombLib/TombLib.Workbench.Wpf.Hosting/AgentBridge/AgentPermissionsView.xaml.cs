using System.Windows.Controls;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// The list of the commands of one tool that an agent may reach, with the button that puts them back to their recommendations. Its data context is an
/// <see cref="AgentToolOptionsViewModel"/>.
/// </summary>
public partial class AgentPermissionsView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AgentPermissionsView"/> class.
    /// </summary>
    public AgentPermissionsView()
        => InitializeComponent();
}
