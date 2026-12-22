#nullable enable

using System.Windows.Controls;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Services;

namespace TombEditor.Features.StatusBar;

public partial class StatusBarView : UserControl
{
    private readonly StatusBarViewModel _viewModel;

    public StatusBarView()
    {
        InitializeComponent();
        _viewModel = new StatusBarViewModel(Editor.Instance);
        DataContext = _viewModel;
    }

    /// <summary>Gets the status of a connected agent, or <see langword="null"/> for a view without the services of the program, which shows none.</summary>
    public AgentStatusViewModel? AgentStatus { get; } = ServiceLocator.GetService<AgentStatusViewModel>();

    public void Cleanup() => _viewModel.Cleanup();
}
