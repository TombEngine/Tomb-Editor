#nullable enable

using System.Windows.Controls;
using TombEditor.Controls;

namespace TombEditor.Features.DockableViews.ImportedGeometryBrowser;

public partial class ImportedGeometryBrowserView : UserControl
{
    private ImportedGeometryBrowserViewModel? _viewModel;
    private EditorItemPreview? _panelItem;

    public ImportedGeometryBrowserView()
        => InitializeComponent();

    /// <summary>Shows the loaded models from now on.</summary>
    /// <param name="viewModel">The view model, which the panel ends.</param>
    /// <param name="preview">The preview of the chosen entry, which the panel ends.</param>
    internal void Attach(ImportedGeometryBrowserViewModel viewModel, EditorItemPreview preview)
    {
        _viewModel = viewModel;
        _panelItem = preview;
        PreviewView.Preview = preview;

        viewModel.SelectedGeometryChanged += (_, geo) =>
        {
            preview.CurrentObject = geo;
            preview.ResetCamera();
        };
        viewModel.ActivationRequested += (_, _) => ActivationRequested?.Invoke(this, System.EventArgs.Empty);
        viewModel.PreviewSettingsChanged += (_, _) => preview.AnimatePreview = viewModel.AnimatesPreview;

        DataContext = viewModel;
    }

    /// <summary>Raised when the panel asks to be brought to the front (the chosen item changed elsewhere).</summary>
    public event System.EventHandler? ActivationRequested;

    public void InitializeRendering()
    {
        if (_viewModel is null || _panelItem is null)
            return;

        _panelItem.InitializePreview();
        _panelItem.AnimatePreview = _viewModel.AnimatesPreview;
    }

    public void FocusSearch() => GeometriesCombo.OpenAndFocusSearch();

    public void Cleanup()
    {
        _viewModel?.Cleanup();
        _panelItem?.Dispose();
    }
}
