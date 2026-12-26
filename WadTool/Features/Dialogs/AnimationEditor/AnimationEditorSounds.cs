#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TombLib.Utils;
using WadTool.Services;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>The sound preview of the animation editor: its switch, its condition and the reference level that has the sounds.</summary>
public sealed partial class AnimationEditorSounds : ObservableObject
{
    private readonly AnimationEditorContext _context;
    private readonly IReferenceLevelService _referenceLevel;
    private readonly AnimationSoundPreview _preview = new();

    [ObservableProperty] private bool _soundPreview;
    [ObservableProperty] private string _soundConditionLabel = "Land";
    [ObservableProperty] private string _soundConditionToolTip = string.Empty;
    [ObservableProperty] private bool _hasReferenceLevel;

    /// <summary>Initializes the sound preview of an editor.</summary>
    /// <param name="context">What the parts of the editor share.</param>
    /// <param name="referenceLevel">The reference level of the program.</param>
    internal AnimationEditorSounds(AnimationEditorContext context, IReferenceLevelService referenceLevel)
    {
        _context = context;
        _referenceLevel = referenceLevel;
    }

    /// <summary>Reads the condition from the configuration. One that the engine of the wad does not have becomes the first one.</summary>
    public void ReadCondition()
    {
        if (!AnimationSoundPreview.HasLiquidConditions(_context.Editor.Wad.GameVersion) && _context.Configuration.AnimationEditor_SoundPreviewType > SoundPreviewType.Water)
            _context.Configuration.AnimationEditor_SoundPreviewType = SoundPreviewType.Land;

        ShowCondition();
    }

    /// <summary>Follows a change of the reference level: there is no preview without one.</summary>
    public void UpdateReferenceLevel()
    {
        if (_context.Panel is not { } panel)
            return;

        panel.Level = _referenceLevel.Level;
        panel.Invalidate();
        SoundPreview = _context.Configuration.AnimationEditor_SoundPreview && _referenceLevel.Level is not null;
        HasReferenceLevel = _referenceLevel.Level is not null;
    }

    /// <summary>Plays the sounds of a game frame of the current animation.</summary>
    /// <param name="gameFrame">The game frame.</param>
    public void Play(int gameFrame)
    {
        if (!_context.Configuration.AnimationEditor_SoundPreview || _referenceLevel.Level is null)
            return;

        _preview.Play(_referenceLevel.Level, _context.Editor.CurrentAnim.WadAnimation, gameFrame, _context.Configuration.AnimationEditor_SoundPreviewType, _context.Editor.Wad.GameVersion,
            (key, args) => _context.ShowPopup(AnimationEditorContext.Localize(key, args), PopupType.Warning));
    }

    [RelayCommand]
    private void ToggleSound()
    {
        if (!RequireReferenceLevel())
            return;

        _context.Configuration.AnimationEditor_SoundPreview = !_context.Configuration.AnimationEditor_SoundPreview;
        SoundPreview = _context.Configuration.AnimationEditor_SoundPreview;
    }

    [RelayCommand]
    private void CycleSoundCondition()
    {
        if (!RequireReferenceLevel())
            return;

        _context.Configuration.AnimationEditor_SoundPreviewType = AnimationSoundPreview.Next(_context.Configuration.AnimationEditor_SoundPreviewType,
            AnimationSoundPreview.HasLiquidConditions(_context.Editor.Wad.GameVersion));

        ShowCondition();
    }

    // Asks for the reference level when there is none.
    private bool RequireReferenceLevel()
        => _referenceLevel.Level is not null || ReferenceLevelPrompt.BrowseAndLoad(_referenceLevel, _context.Owner);

    private void ShowCondition()
    {
        string condition = _context.Configuration.AnimationEditor_SoundPreviewType.ToString();

        SoundConditionLabel = condition;
        SoundConditionToolTip = "Sound preview type: " + condition.SplitCamelcase();
    }
}
