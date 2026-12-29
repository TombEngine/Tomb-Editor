#nullable enable

using System.Windows.Controls;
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

    /// <summary>Starts to show the hints about selected diagonal steps that the engine of the level cannot hold, and the autosave status.</summary>
    /// <param name="localizationService">The texts of the program.</param>
    public void Translate(ILocalizationService localizationService) => _viewModel?.Translate(localizationService);

    public void Cleanup() => _viewModel?.Cleanup();
}
