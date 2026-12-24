using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor;

public class TombEditorAnimatedTexturesContext : TombLib.WPF.Features.AnimatedTextures.IAnimatedTexturesContext, IDisposable
{
	private readonly Editor _editor;
	private readonly List<AnimatedTextureSet> _editedSets;
	private readonly string _title;
	private List<AnimatedTextureSet> _knownSets;

	/// <param name="editor">The editor.</param>
	/// <param name="title">The name of the undo steps, the title of the window.</param>
	public TombEditorAnimatedTexturesContext(Editor editor, string title = "")
	{
		_editor = editor;
		_title = title;
		_editedSets = AnimatedTextureSets;
		_knownSets = [.. _editedSets];

		// The window writes into the sets, and older undo steps hold the objects that are in the list now, so it gets copies.
		for (int i = 0; i < _editedSets.Count; i++)
			_editedSets[i] = _editedSets[i].Clone();

		_editor.EditorEventRaised += EditorEventRaised;
	}

	/// <summary>Stops listening to editor events.</summary>
	public void Dispose() => _editor.EditorEventRaised -= EditorEventRaised;

	/// <summary>
	/// Makes one undo step of what changed in the sets since the last call, and marks the level unsaved. The window writes the sets in place and says nothing of what it
	/// changed. A level that replaced the edited one is left alone, and so are settings that replaced the edited ones.
	/// </summary>
	public void RecordChanges()
	{
		if (!ReferenceEquals(_editedSets, AnimatedTextureSets) || AnimatedTextureSet.AreSame(_knownSets, _editedSets))
			return;

		// Captured now, because other settings may have changed while the window was open.
		LevelSettingsSnapshot before = LevelSettingsSnapshot.Capture(_editor.Level, _editor.Level.Settings);
		before.Settings.AnimatedTextureSets = _knownSets;

		using (_editor.UndoManager.BeginNamedStep(_title))
			_editor.UndoManager.PushLevelSettingsChanged(before);

		// The window goes on writing into the sets of the level, which the step must not follow.
		before.DetachAppliedSets();

		_knownSets = _editedSets.ConvertAll(static set => set.Clone());
		_editor.HasUnsavedChanges = true;
	}

	private void EditorEventRaised(IEditorEvent obj)
	{
		// TODO: Rebind the window to the new settings, textures and level instead of closing it when these events arrive.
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
