#nullable enable

using System.Windows.Controls;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.StatusBar;

public partial class StatusBarView : UserControl
{
    private StatusBarViewModel? _viewModel;

    public StatusBarView()
    {
        InitializeComponent();
    }

    /// <summary>Gives the bar its view model, which it shows until <see cref="Cleanup"/>.</summary>
    /// <param name="viewModel">The view model, which the bar ends.</param>
    internal void Attach(StatusBarViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    /// <summary>Gets the status of a connected agent, or <see langword="null"/> for a view without the services of the program, which shows none.</summary>
    public AgentStatusViewModel? AgentStatus { get; } = ServiceLocator.GetService<AgentStatusViewModel>();

    /// <summary>Starts to show the hints about selected diagonal steps that the engine of the level cannot hold.</summary>
    /// <param name="localizationService">The texts of the program.</param>
    public void ShowStepHints(ILocalizationService localizationService) => _viewModel?.ShowStepHints(localizationService);

    public void Cleanup() => _viewModel?.Cleanup();
}
