#nullable enable

using System.Windows.Controls;

namespace TombEditor.Features.Panel3D.ObjectBrush;

public partial class ObjectBrushToolboxView : UserControl
{
    private ObjectBrushToolboxViewModel? _viewModel;

    public ObjectBrushToolboxView()
    {
        InitializeComponent();
    }

    /// <summary>Shows the settings of the object brush from now on.</summary>
    /// <param name="viewModel">The view model, which the toolbox ends.</param>
    internal void Attach(ObjectBrushToolboxViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    /// <summary>
    /// Cleans up the ViewModel, which hears no message afterwards.
    /// Safe to call multiple times.
    /// </summary>
    public void Cleanup()
    {
        _viewModel?.Cleanup();
    }
}
