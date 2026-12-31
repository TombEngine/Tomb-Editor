#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using TombEditor.Controls;
using TombLib.LevelData;

namespace TombEditor.Features.Dialogs.TexturePreview;

/// <summary>
/// View-model for <see cref="TexturePreviewWindow"/>: holds the texture displayed
/// by the read-only preview map view.
/// </summary>
internal partial class TexturePreviewWindowViewModel : ObservableObject
{
	[ObservableProperty] private LevelTexture? _visibleTexture;

	public TexturePreviewWindowViewModel(LevelTexture? texture, TextureMapSource mapSource)
	{
		_visibleTexture = texture;
		MapSource = mapSource;
	}

	/// <summary>Gets what the texture map of the window reads.</summary>
	public TextureMapSource MapSource { get; }
}
