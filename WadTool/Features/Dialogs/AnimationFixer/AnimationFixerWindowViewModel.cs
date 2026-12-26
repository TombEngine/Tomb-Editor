#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.MessageBox;
using System.Collections.Generic;
using System.Linq;
using TombLib.Graphics;
using TombLib.LevelData.Analysis.WadValidation;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using WadTool.Editors;

namespace WadTool.Features.Dialogs.AnimationFixer;

/// <summary>
/// The three-way result of the animation fixer dialog (fixed / nothing fixed / cancelled),
/// which a WPF <see cref="bool"/>? dialog result can't express.
/// </summary>
public enum AnimationFixerOutcome
{
    /// <summary>User cancelled the dialog or declined the legacy-engine warning.</summary>
    Cancelled,

    /// <summary>User confirmed, but no properties were selected or there was nothing to fix.</summary>
    NothingFixed,

    /// <summary>At least one animation was fixed and an undo entry was pushed.</summary>
    Fixed
}

public partial class AnimationFixerWindowViewModel : DialogViewModel
{
    private readonly AnimationEditor _editor;
    private readonly List<AnimationNode> _animations;
    private readonly ILocalizationService _localization;

    [ObservableProperty] private bool _fixEndFrame;
    [ObservableProperty] private bool _fixNextAnimation;
    [ObservableProperty] private bool _fixNextFrame;
    [ObservableProperty] private bool _fixStateChangeRanges;
    [ObservableProperty] private bool _fixStateChangeNextAnimation;
    [ObservableProperty] private bool _fixStateChangeNextFrame;
    [ObservableProperty] private bool _restoreAnimationName;

    /// <summary>Comma-separated indices of the animations that were changed (read by the call site).</summary>
    public string ChangedAnimations { get; private set; } = string.Empty;

    public AnimationFixerOutcome Outcome { get; private set; } = AnimationFixerOutcome.Cancelled;

    /// <summary>Exposed so the window can persist its placement into the configuration.</summary>
    public Configuration Configuration => _editor.Configuration;

    public AnimationFixerWindowViewModel(AnimationEditor editor, List<AnimationNode> animations,
        ILocalizationService? localizationService = null)
    {
        _editor = editor;
        _animations = animations;
        _localization = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);
    }

    // The repairs that the user chose.
    private WadAnimationFix[] GetFixes()
    {
        var choices = new (WadAnimationFix Fix, bool IsChosen)[]
        {
            (WadAnimationFix.EndFrame, FixEndFrame),
            (WadAnimationFix.NextAnimation, FixNextAnimation),
            (WadAnimationFix.NextFrame, FixNextFrame),
            (WadAnimationFix.StateChangeRanges, FixStateChangeRanges),
            (WadAnimationFix.StateChangeNextAnimation, FixStateChangeNextAnimation),
            (WadAnimationFix.StateChangeNextFrame, FixStateChangeNextFrame),
            (WadAnimationFix.Name, RestoreAnimationName)
        };

        return [.. choices.Where(static choice => choice.IsChosen).Select(static choice => choice.Fix)];
    }

    // Repairs the animations, pushes the undo step of the ones that changed and announces them.
    private bool FixAnimations()
    {
        var steps = _animations.ToDictionary(static animation => animation.Index, animation => (UndoRedoInstance)new AnimationUndoInstance(_editor, animation));

        // The rules count the frames, so the wad animations need the key frames that the editor has now.
        foreach (var animation in _editor.Animations)
            _ = animation.StoreKeyFrames();

        var changed = WadAnimationFixer.Fix(
            _editor.Animations.ConvertAll(static animation => animation.WadAnimation),
            [.. _animations.Select(static animation => animation.Index)],
            GetFixes(),
            _editor.Wad.GameVersion,
            _editor.Moveable.Id.TypeId);

        if (changed.Count == 0)
            return false;

        _editor.UndoManager.Push([.. changed.Select(index => steps[index])]);
        ChangedAnimations = string.Join(", ", changed);

        foreach (int index in changed)
            _ = _editor.Messenger.Send(new AnimationChangedMessage(_editor.Animations[index], false));

        return true;
    }

    [RelayCommand]
    private void Confirm()
    {
        if (_animations is not null && _animations.Count > 0 &&
            UserDialogs.Show(WPFUtils.GetWindowOwner(),
                                _localization["LegacyEngineWarningMessage"], _localization["LegacyEngineWarningTitle"],
                                MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) == MessageBoxOutcome.OK)
        {
            if (FixAnimations())
            {
                Outcome = AnimationFixerOutcome.Fixed;
                RequestClose(true);
            }
            else
            {
                Outcome = AnimationFixerOutcome.NothingFixed;
                RequestClose(false);
            }
        }
        else
        {
            Outcome = AnimationFixerOutcome.Cancelled;
            RequestClose(false);
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        Outcome = AnimationFixerOutcome.Cancelled;
        RequestClose(false);
    }
}
