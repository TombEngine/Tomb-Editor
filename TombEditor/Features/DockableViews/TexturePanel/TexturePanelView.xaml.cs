#nullable enable

using System.Windows.Controls;
using TombLib.Utils;

namespace TombEditor.Features.DockableViews.TexturePanel;

public partial class TexturePanelView : UserControl
{
	private readonly TexturePanelViewModel _viewModel;

	public TexturePanelView()
	{
		InitializeComponent();

		// Bridge the texture-map selection back to Editor state.
		MapView.SelectedTextureChanged += (_, _) =>
			Editor.Instance.SelectedTexture = MapView.SelectedTexture;

		_viewModel = new TexturePanelViewModel(Editor.Instance);
		_viewModel.RequestResetVisibleTexture += (_, tex) => MapView.ResetVisibleTexture(tex);
		_viewModel.RequestShowTexture += (_, area) => MapView.ShowTexture(area);
		_viewModel.RequestSelectTexture += (_, area) => MapView.SelectedTexture = area;
		_viewModel.RequestActivation += (_, _) => ActivationRequested?.Invoke(this, System.EventArgs.Empty);
		_viewModel.RequestInvalidate += (_, _) => MapView.InvalidateBitmapCache();

		DataContext = _viewModel;
	}

	/// <summary>Raised when the panel asks to be brought to the front.</summary>
	public event System.EventHandler? ActivationRequested;

	public void FocusSearch() => TexturesCombo.OpenAndFocusSearch();

	/// <summary>Shows a texture area of a level texture, scrolled to it and selected, and asks to be brought to the front.</summary>
	/// <param name="texture">The texture area; an area of no level texture changes nothing.</param>
	public void ShowTexture(TextureArea texture) => _viewModel.ShowTexture(texture);

	public void Cleanup() => _viewModel.Cleanup();
}
