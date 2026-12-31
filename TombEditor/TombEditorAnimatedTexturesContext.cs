using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Picks;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor;

internal sealed class TombEditorAnimatedTexturesContext : TombLib.WPF.Features.AnimatedTextures.IAnimatedTexturesContext, IDisposable
{
	private readonly ViewMessages _messages;
	private readonly ILevelSessionHost _sessions;
	private readonly ICurrent<IPickService> _picks;
	private readonly ICurrent<EditorUndoManager> _undo;
	private readonly ICurrent<ILevelDocument> _document;
	private readonly List<AnimatedTextureSet> _editedSets;
	private readonly string _title;
	private List<AnimatedTextureSet> _knownSets;

	/// <param name="messages">The messages of the services.</param>
	/// <param name="sessions">Holds the open level.</param>
	/// <param name="picks">Has the texture that the user picked.</param>
	/// <param name="undo">The undo history.</param>
	/// <param name="document">The level document.</param>
	/// <param name="title">The name of the undo steps, the title of the window.</param>
	public TombEditorAnimatedTexturesContext(
		ViewMessages messages,
		ILevelSessionHost sessions,
		ICurrent<IPickService> picks,
		ICurrent<EditorUndoManager> undo,
		ICurrent<ILevelDocument> document,
		string title = "")
	{
		_messages = messages;
		_sessions = sessions;
		_picks = picks;
		_undo = undo;
		_document = document;
		_title = title;
		_editedSets = AnimatedTextureSets;
		_knownSets = [.. _editedSets];

		// The window writes into the sets, and older undo steps hold the objects that are in the list now, so it gets copies.
		for (int i = 0; i < _editedSets.Count; i++)
			_editedSets[i] = _editedSets[i].Clone();

		// TODO: Rebind the window to the new settings, textures and level instead of closing it when these messages arrive.
		// The window keeps the list of animated texture sets, which belongs to the settings that were replaced, so it closes. It does not
		// rebind: the message comes after the swap, so a cell edit that is pending in the grid can only be committed into the replaced
		// sets, and the frame, preview and map state of the window is built from those objects.
		messages.For(this)
			.On<LevelOpenedMessage>(static (context, _) => context.OnContextInvalidated?.Invoke())
			.On<LoadedTexturesChangedMessage>(static (context, _) => context.OnContextInvalidated?.Invoke())
			.On<LevelSettingsReplacedMessage>(static (context, _) => context.OnContextInvalidated?.Invoke())
			// Update animated texture set combo box
			.On<AnimatedTexturesChangedMessage>(static (context, _) => context.OnAnimatedTexturesChanged?.Invoke());
	}

	private Level Level => _sessions.Current.Level;

	/// <summary>Stops listening to the messages.</summary>
	public void Dispose() => _messages.Stop(this);

	/// <summary>
	/// Makes one undo step of what changed in the sets since the last call, and marks the level unsaved. The window writes the sets in place and says nothing of what it
	/// changed. A level that replaced the edited one is left alone, and so are settings that replaced the edited ones.
	/// </summary>
	public void RecordChanges()
	{
		if (!ReferenceEquals(_editedSets, AnimatedTextureSets) || AnimatedTextureSet.AreSame(_knownSets, _editedSets))
			return;

		// Captured now, because other settings may have changed while the window was open.
		LevelSettingsSnapshot before = LevelSettingsSnapshot.Capture(Level, Level.Settings);
		before.Settings.AnimatedTextureSets = _knownSets;

		using (_undo.Value.BeginNamedStep(_title))
			_undo.Value.PushLevelSettingsChanged(before);

		// The window goes on writing into the sets of the level, which the step must not follow.
		before.DetachAppliedSets();

		_knownSets = _editedSets.ConvertAll(static set => set.Clone());
		_document.Value.MarkChanged();
	}

	public TextureArea SelectedTexture
	{
		get => _picks.Value.Texture;
		set => _picks.Value.SelectTexture(value);
	}

	public List<Texture> AvailableTextures => Level.Settings.Textures
		.Where(x => x is not null)
		.Cast<Texture>()
		.ToList();

	public Action OnAnimatedTexturesChanged { get; set; }

	public Action OnContextInvalidated { get; set; }

	public List<AnimatedTextureSet> AnimatedTextureSets => Level.Settings.AnimatedTextureSets;

	public TRVersion.Game Version => Level.Settings.GameVersion;
}
