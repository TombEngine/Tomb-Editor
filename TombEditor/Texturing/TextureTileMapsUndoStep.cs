#nullable enable

using System.Collections.Generic;
using TombLib.LevelData;

namespace TombEditor.Texturing;

/// <summary>
/// Collects the changes that a window makes to the footstep sounds, the bump mapping levels and the custom bump files of the textures of the level into one undo
/// step of the level settings, the step that <c>textures.set-footstep</c> and <c>textures.set-bump</c> make as well.
/// </summary>
/// <remarks>
/// The window changes the live textures, so the level shows each change at once. The settings are captured before the first change, and each texture gets copies
/// of its squares before its first change (<see cref="LevelTexture.DetachTileMaps"/>): a copy of the settings shares the squares with the live texture, so without
/// the copies the change would reach the capture and the older steps of the history too.
/// </remarks>
public sealed class TextureTileMapsUndoStep
{
    private readonly EditorUndoManager _undo;
    private readonly HashSet<LevelTexture> _detached = new(ReferenceEqualityComparer.Instance);
    private LevelSettingsSnapshot? _before;

    /// <summary>
    /// Initializes a new instance of the <see cref="TextureTileMapsUndoStep"/> class.
    /// </summary>
    /// <param name="undo">The undo history of the level whose textures the window changes.</param>
    public TextureTileMapsUndoStep(EditorUndoManager undo)
        => _undo = undo;

    /// <summary>
    /// Prepares a change of the squares or the custom bump file of a texture of the level. Call it before each change.
    /// </summary>
    /// <param name="texture">The live texture that is about to change.</param>
    public void BeforeChange(LevelTexture texture)
    {
        _before ??= LevelSettingsSnapshot.Capture(_undo.Level, _undo.Level.Settings);

        if (_detached.Add(texture))
            texture.DetachTileMaps();
    }

    /// <summary>
    /// Pushes the changes since the first <see cref="BeforeChange"/> as one undo step named <paramref name="title"/>, when they changed anything, and starts over.
    /// </summary>
    /// <param name="title">The name of the step, the title of the window.</param>
    /// <returns>Whether a step was pushed.</returns>
    public bool Push(string? title)
    {
        if (_before is not { } before)
            return false;

        _before = null;
        _detached.Clear();

        using (_undo.BeginNamedStep(title))
            return _undo.PushLevelSettingsChanged(before);
    }
}
