#nullable enable

using System.Windows.Controls;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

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

    /// <summary>Starts to show the hints about selected diagonal steps that the engine of the level cannot hold.</summary>
    /// <param name="localizationService">The texts of the program.</param>
    public void ShowStepHints(ILocalizationService localizationService) => _viewModel.ShowStepHints(localizationService);

    public void Cleanup() => _viewModel.Cleanup();
}
