#nullable enable

using System.Windows.Controls;

namespace TombEditor.Features.StatisticsBar;

public partial class StatisticsBarView : UserControl
{
    private StatisticsBarViewModel? _viewModel;

    public StatisticsBarView()
    {
        InitializeComponent();
    }

    /// <summary>Gives the bar its view model, which it shows until <see cref="Cleanup"/>.</summary>
    /// <param name="viewModel">The view model, which the bar ends.</param>
    internal void Attach(StatisticsBarViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    public void Cleanup() => _viewModel?.Cleanup();
}
