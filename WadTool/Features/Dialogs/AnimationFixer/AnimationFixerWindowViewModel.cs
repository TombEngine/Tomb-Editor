#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.MessageBox;
using System.Collections.Generic;
using TombLib.Graphics;
using TombLib.LevelData.Analysis.WadValidation;
using TombLib.Utils;
using TombLib.Wad.Catalog;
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

    private bool FixAnimation(AnimationNode animation)
    {
        bool anyChange = false;

        var wadAnim = animation.WadAnimation;
        var maxFrames = wadAnim.GetRealNumberOfFrames();

        if (FixEndFrame && WadAnimationRules.IsEndFramePastFrames(wadAnim))
        {
            wadAnim.EndFrame = (ushort)(wadAnim.GetRealNumberOfFrames() - 1);
            anyChange = true;
        }

        if (FixNextAnimation && WadAnimationRules.IsNextAnimationMissing(wadAnim, _editor.Animations.Count))
        {
            wadAnim.NextAnimation %= (ushort)_editor.Animations.Count;
            anyChange = true;
        }

        if (FixNextFrame && WadAnimationRules.IsNextFramePastEnd(wadAnim, _editor.Animations[wadAnim.NextAnimation].WadAnimation))
        {
            wadAnim.NextFrame = _editor.Animations[wadAnim.NextAnimation].WadAnimation.EndFrame;
            anyChange = true;
        }

        if (RestoreAnimationName)
        {
            wadAnim.Name = TrCatalog.GetAnimationName(_editor.Wad.GameVersion, _editor.Moveable.Id.TypeId, (uint)animation.Index);
            anyChange = true;
        }

        foreach (var sch in wadAnim.StateChanges)
            foreach (var disp in sch.Dispatches)
            {
                if (FixStateChangeRanges)
                {
                    if (WadAnimationRules.IsHighFramePastFrames(disp, wadAnim))
                    {
                        disp.OutFrame = (ushort)(maxFrames > 0 ? maxFrames - 1 : maxFrames);
                        anyChange = true;
                    }

                    if (WadAnimationRules.IsLowFrameAfterHighFrame(disp))
                    {
                        disp.InFrame = disp.OutFrame;
                        anyChange = true;
                    }
                }

                if (FixStateChangeNextAnimation && WadAnimationRules.IsNextAnimationMissing(disp, _editor.Animations.Count))
                {
                    disp.NextAnimation = (ushort)(_editor.Animations.Count - 1);
                    anyChange = true;
                }

                if (FixStateChangeNextFrame &&
                    !WadAnimationRules.IsNextAnimationMissing(disp, _editor.Animations.Count) && WadAnimationRules.IsNextFramePastEnd(disp, _editor.Animations[disp.NextAnimation].WadAnimation))
                {
                    disp.NextLowFrame = _editor.Animations[disp.NextAnimation].WadAnimation.EndFrame;
                    anyChange = true;
                }
            }

        if (anyChange)
        {
            if (string.IsNullOrEmpty(ChangedAnimations))
                ChangedAnimations = animation.Index.ToString();
            else
                ChangedAnimations += ", " + animation.Index.ToString();
        }

        return anyChange;
    }

    [RelayCommand]
    private void Confirm()
    {
        if (_animations is not null && _animations.Count > 0 &&
            UserDialogs.Show(WPFUtils.GetWindowOwner(),
                                _localization["LegacyEngineWarningMessage"], _localization["LegacyEngineWarningTitle"],
                                MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) == MessageBoxOutcome.OK)
        {
            var undoList = new List<UndoRedoInstance>();

            foreach (var anim in _animations)
            {
                undoList.Add(new AnimationUndoInstance(_editor, anim));

                if (FixAnimation(anim))
                    _editor.Messenger.Send(new AnimationChangedMessage(anim, false));
                else
                    undoList.RemoveAt(undoList.Count - 1);
            }

            if (undoList.Count > 0)
            {
                _editor.UndoManager.Push(undoList);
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
