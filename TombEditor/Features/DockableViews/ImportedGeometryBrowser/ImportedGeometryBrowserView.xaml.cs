#nullable enable

using System.Linq;
using System.Windows.Controls;
using TombEditor.Controls;
using TombEditor.Settings;

namespace TombEditor.Features.DockableViews.ImportedGeometryBrowser;

public partial class ImportedGeometryBrowserView : UserControl
{
    private readonly ImportedGeometryBrowserViewModel _viewModel;
    private readonly EditorItemPreview _panelItem;

    public ImportedGeometryBrowserView()
    {
        InitializeComponent();

        _panelItem = new EditorItemPreview(Editor.Instance);
        PreviewView.Preview = _panelItem;

        _viewModel = new ImportedGeometryBrowserViewModel(Editor.Instance);
        _viewModel.SelectedGeometryChanged += (_, geo) =>
        {
            // Mirror SelectedGeometry into the native preview's CurrentObject; the preview
            // listens to Editor.ChosenItemsChangedEvent on its own to reset the camera.
            _panelItem.CurrentObject = geo;
        };

        DataContext = _viewModel;
        Editor.Instance.EditorEventRaised += OnEditorEvent;
    }

    /// <summary>Raised when the panel asks to be brought to the front (the chosen item changed elsewhere).</summary>
    public event System.EventHandler? ActivationRequested;

    private void OnEditorEvent(IEditorEvent editorEvent)
    {
        if (editorEvent is Editor.ConfigurationChangedEvent)
            _panelItem.AnimatePreview = Editor.Instance.Settings.Get(ItemPreviewSettings.Animate);
        else if (editorEvent is Editor.ChosenItemsChangedEvent { Current: { } chosen } && chosen.OfType<TombLib.LevelData.ImportedGeometry>().Any())
            ActivationRequested?.Invoke(this, System.EventArgs.Empty);
    }

    public void InitializeRendering()
    {
        _panelItem.InitializePreview();
        _panelItem.AnimatePreview = Editor.Instance.Settings.Get(ItemPreviewSettings.Animate);
    }

    public void FocusSearch() => GeometriesCombo.OpenAndFocusSearch();

    public void Cleanup()
    {
        Editor.Instance.EditorEventRaised -= OnEditorEvent;
        _viewModel.Cleanup();
        _panelItem.Dispose();
    }
}
