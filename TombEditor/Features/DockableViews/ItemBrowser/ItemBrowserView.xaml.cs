#nullable enable

using System.Windows.Controls;
using TombEditor.Controls;
using TombLib.Wad;

namespace TombEditor.Features.DockableViews.ItemBrowser;

public partial class ItemBrowserView : UserControl
{
    private ItemBrowserViewModel? _viewModel;
    private EditorItemPreview? _panelItem;

    public ItemBrowserView()
        => InitializeComponent();

    /// <summary>Shows the items of the loaded wads from now on.</summary>
    /// <param name="viewModel">The view model, which the panel ends.</param>
    /// <param name="preview">The preview of the chosen entry, which the panel ends.</param>
    internal void Attach(ItemBrowserViewModel viewModel, EditorItemPreview preview)
    {
        _viewModel = viewModel;
        _panelItem = preview;
        PreviewView.Preview = preview;

        viewModel.SelectedItemChanged += OnSelectedItemChanged;
        viewModel.ResetCameraRequested += (_, _) => preview.ResetCamera();
        viewModel.ActivationRequested += (_, _) => ActivationRequested?.Invoke(this, System.EventArgs.Empty);
        viewModel.PreviewSettingsChanged += (_, _) => preview.AnimatePreview = viewModel.AnimatesPreview;

        DataContext = viewModel;
        viewModel.ShowLevel();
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

    public void FocusSearch() => ItemsCombo.OpenAndFocusSearch();

    public void Cleanup()
    {
        _viewModel?.Cleanup();
        _panelItem?.Dispose();
    }

    private void OnSelectedItemChanged(object? sender, IWadObject? wadObject)
    {
        if (_viewModel is null || _panelItem is null)
            return;

        _panelItem.CurrentObject = _viewModel.GetRenderObject(wadObject);
        _panelItem.ResetCamera();
    }
}
