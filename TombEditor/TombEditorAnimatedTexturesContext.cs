using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor;

public class TombEditorAnimatedTexturesContext : TombLib.WPF.Features.AnimatedTextures.IAnimatedTexturesContext, IDisposable
{
	private readonly Editor _editor;

	public TombEditorAnimatedTexturesContext(Editor editor)
	{
		_editor = editor;
		_editor.EditorEventRaised += EditorEventRaised;
	}

	/// <summary>Stops listening to editor events.</summary>
	public void Dispose() => _editor.EditorEventRaised -= EditorEventRaised;

	private void EditorEventRaised(IEditorEvent obj)
	{
		// @FIXME: Proper event handling for these events was removed, because there were
		// serious issues with DarkDataGridView on level reloading or unloading textures.
		// The window keeps the list of animated texture sets, which belongs to the settings that were replaced, so it closes. It does not
		// rebind: the event comes after the swap, so a cell edit that is pending in the grid can only be committed into the replaced
		// sets, and the frame, preview and map state of the window is built from those objects.
		if (obj is Editor.LevelChangedEvent or Editor.LoadedTexturesChangedEvent or Editor.LevelSettingsReplacedEvent)
			OnContextInvalidated?.Invoke();

		// Update animated texture set combo box
		if (obj is Editor.AnimatedTexturesChangedEvent)
			OnAnimatedTexturesChanged?.Invoke();
	}

	public TextureArea SelectedTexture
	{
		get => _editor.SelectedTexture;
		set => _editor.SelectedTexture = value;
	}

	public List<Texture> AvailableTextures => _editor.Level.Settings.Textures
		.Where(x => x is not null)
		.Cast<Texture>()
		.ToList();

	public Action OnAnimatedTexturesChanged { get; set; }

	public Action OnContextInvalidated { get; set; }

	public List<AnimatedTextureSet> AnimatedTextureSets => _editor.Level.Settings.AnimatedTextureSets;

	public TRVersion.Game Version => _editor.Level.Settings.GameVersion;
}
