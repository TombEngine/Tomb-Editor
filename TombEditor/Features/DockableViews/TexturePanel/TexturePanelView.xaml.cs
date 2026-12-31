#nullable enable

using System.Windows.Controls;
using TombLib.Utils;

namespace TombEditor.Features.DockableViews.TexturePanel;

public partial class TexturePanelView : UserControl
{
	private TexturePanelViewModel? _viewModel;

	public TexturePanelView()
	{
		InitializeComponent();
	}

	/// <summary>Shows the textures of the open level from now on. The map of the panel is attached by itself, before.</summary>
	/// <param name="viewModel">The view model, which the panel ends.</param>
	internal void Attach(TexturePanelViewModel viewModel)
	{
		_viewModel = viewModel;

		// The texture that the user marks on the map is the picked one.
		MapView.SelectedTextureChanged += (_, _) => viewModel.PickTexture(MapView.SelectedTexture);

		_viewModel.RequestResetVisibleTexture += (_, tex) => MapView.ResetVisibleTexture(tex);
		_viewModel.RequestShowTexture += (_, area) => MapView.ShowTexture(area);
		_viewModel.RequestSelectTexture += (_, area) => MapView.SelectedTexture = area;
		_viewModel.RequestActivation += (_, _) => ActivationRequested?.Invoke(this, System.EventArgs.Empty);
		_viewModel.RequestInvalidate += (_, _) => MapView.InvalidateBitmapCache();

		DataContext = _viewModel;
		_viewModel.ShowLevel();
	}

	/// <summary>Raised when the panel asks to be brought to the front.</summary>
	public event System.EventHandler? ActivationRequested;

	public void FocusSearch() => TexturesCombo.OpenAndFocusSearch();

	/// <summary>Shows a texture area of a level texture, scrolled to it and selected, and asks to be brought to the front.</summary>
	/// <param name="texture">The texture area; an area of no level texture changes nothing.</param>
	public void ShowTexture(TextureArea texture) => _viewModel?.ShowTexture(texture);

	public void Cleanup() => _viewModel?.Cleanup();
}
