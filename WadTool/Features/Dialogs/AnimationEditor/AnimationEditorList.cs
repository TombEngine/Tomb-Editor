#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Linq;
using System.Numerics;
using TombLib.Graphics;
using TombLib.WPF;
using WadTool.Editors;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>The animation list: the rows that the filter shows, and the one of the current animation, which the other parts of the editor show too.</summary>
public sealed partial class AnimationEditorList : ObservableObject
{
    private readonly AnimationEditorContext _context;
    private readonly AnimationEditorParameters _parameters;
    private readonly AnimationEditorKeyFrame _keyFrame;
    private readonly AnimationEditorTimeline _timeline;
    private readonly AnimationEditorPlayback _playback;

    // Whether the rows are made again, which selects no other animation.
    private bool _isRebuilding;

    [ObservableProperty] private string _filterText = string.Empty;
    [ObservableProperty] private AnimListItem? _selectedAnim;

    /// <summary>Initializes the animation list of an editor.</summary>
    /// <param name="context">What the parts of the editor share.</param>
    /// <param name="parameters">The fields that show the parameters of the current animation.</param>
    /// <param name="keyFrame">The fields that show the key frame at the cursor.</param>
    /// <param name="timeline">The timeline of the current animation.</param>
    /// <param name="playback">The playback, which keeps the cursor and the grid when it goes to another animation.</param>
    internal AnimationEditorList(AnimationEditorContext context, AnimationEditorParameters parameters, AnimationEditorKeyFrame keyFrame, AnimationEditorTimeline timeline, AnimationEditorPlayback playback)
    {
        _context = context;
        _parameters = parameters;
        _keyFrame = keyFrame;
        _timeline = timeline;
        _playback = playback;
        Selection = new AnimationListSelection(Animations, () => SelectedAnim is not null);
        _parameters.Renamed += UpdateLabel;
    }

    /// <summary>Gets the rows that the filter shows.</summary>
    public RangeObservableCollection<AnimListItem> Animations { get; } = [];

    /// <summary>Gets the animations that the user selected in the list.</summary>
    public AnimationListSelection Selection { get; }

    private AnimationEditor Editor => _context.Editor;

    /// <summary>A click on the list resets the start of a chained playback and the grid position.</summary>
    public void OnClicked()
    {
        if (Editor.CurrentAnim is not null && SelectedAnim is not null)
            _playback.RestartAtCurrentAnimation();
    }

    /// <summary>Makes an animation the current one and shows it in every part of the editor.</summary>
    /// <param name="node">The animation, or <see langword="null"/> when there is none any more.</param>
    internal void Show(AnimationNode? node)
    {
        if (_context.TrackBar is not { } trackBar || _context.Panel is not { } panel)
            return;

        AnimationNode? previous = Editor.CurrentAnim;

        bool hasSameFrames = previous is not null && node is not null && previous.Index == node.Index &&
            previous.DirectXAnimation.KeyFrames.Count == node.DirectXAnimation.KeyFrames.Count;

        Editor.CurrentAnim = node;
        Editor.Edit.End();
        _parameters.Read(node);
        trackBar.Animation = node;
        _timeline.ReadKeyFrames();

        if (!hasSameFrames)
        {
            if (!_playback.IsPlaying)
                trackBar.Value = 0;

            _timeline.SelectFrame();
            trackBar.ResetSelection();
        }

        if (node?.DirectXAnimation.KeyFrames.Count > 0)
            panel.Model.BuildAnimationPose(Editor.CurrentKeyFrame);

        // Continue scrolling the grid if we're in chain playback mode.
        if (!(_context.Configuration.AnimationEditor_ChainPlayback && _playback.IsPlaying))
            panel.GridPosition = Vector3.Zero;

        panel.Invalidate();
        _timeline.UpdateStatus();

        if (node is not null)
            Editor.Messenger.Send(new CurrentAnimationChangedMessage(previous, node));
    }

    /// <summary>Shows the animation with a number, also when the filter hides it.</summary>
    /// <param name="index">The number of the animation.</param>
    internal void Show(int index)
    {
        if (Animations.FirstOrDefault(item => item.Node.Index == index) is { } row)
        {
            SelectedAnim = row;
            return;
        }

        if (Editor.Animations.FirstOrDefault(node => node.Index == index) is not { } hidden)
            return;

        SelectedAnim = null;
        Show(hidden);
    }

    /// <summary>Adds the row of a new animation, which the filter does not hide yet, and shows the animation.</summary>
    /// <param name="node">The animation.</param>
    internal void AddRow(AnimationNode node)
    {
        var row = CreateRow(node);

        Animations.Add(row);
        SelectedAnim = row;
    }

    /// <summary>Rebuilds the animation list after the animations changed and keeps the current animation, or selects another one when it is gone.</summary>
    internal void Rebuild()
    {
        ShowMatchingAnimations();

        if (Editor.Animations.Count == 0)
        {
            Show(null);
        }
        else if (Editor.CurrentAnim is { } current && Editor.Animations.Contains(current))
        {
            SelectedAnim = Animations.FirstOrDefault(row => ReferenceEquals(row.Node, current));
        }
        else if (Animations.Count > 0)
        {
            SelectedAnim = Animations.FirstOrDefault(row => row.Node.Index == Editor.CurrentAnim?.Index) ?? Animations[0];
        }
        else if (Editor.CurrentAnim is not null)
        {
            // The filter hides every animation that is left, and the current one was deleted: an edit of it would come back over another one with the undo.
            FilterText = string.Empty;
            Rebuild();
            return;
        }

        _timeline.UpdateStatus();
    }

    /// <summary>Follows an undo step that put the animations back, and shows the one that was the current one then.</summary>
    /// <param name="change">The animations that were current and selected then.</param>
    internal void Restore(AnimationListChangedMessage change)
    {
        ShowMatchingAnimations();

        if (change.Current is null)
            Show(null);
        else
            SelectedAnim = FindOrUnfilter(change.Current);

        Selection.Select(change.Selected);
        _timeline.UpdateStatus();
    }

    /// <summary>Handles an animation replaced by undo/redo: swaps the list item for the new node and optionally selects it.</summary>
    /// <param name="animation">The new node.</param>
    /// <param name="focus">Whether the list shows the animation.</param>
    internal void Replace(AnimationNode animation, bool focus)
    {
        AnimListItem? row = focus ? FindOrUnfilter(animation) : Animations.FirstOrDefault(entry => entry.Node.Index == animation.Index);

        if (row is null)
            return;

        AnimationNode old = row.Node;

        // The cursor stays on its frame when the animation still has the same ones.
        int? cursor = animation.DirectXAnimation.KeyFrames.Count == old.DirectXAnimation.KeyFrames.Count && animation.WadAnimation.FrameRate == old.WadAnimation.FrameRate
            ? _context.TrackBar?.Value
            : null;

        AnimListItem newRow = CreateRow(animation);
        bool wasSelected = ReferenceEquals(row, SelectedAnim);

        _isRebuilding = true;

        try
        {
            Animations[Animations.IndexOf(row)] = newRow;

            if (wasSelected)
                SelectedAnim = newRow;
        }
        finally
        {
            _isRebuilding = false;
        }

        if (focus)
        {
            if (ReferenceEquals(SelectedAnim, newRow))
                Show(animation);
            else
                SelectedAnim = newRow;

            if (_context.TrackBar is { } trackBar)
                trackBar.Value = cursor ?? trackBar.Minimum;

            _keyFrame.Read();
        }

        _context.IsSaved = false;
    }

    /// <summary>Shows the name of the current animation in its row again.</summary>
    internal void UpdateLabel()
    {
        if (SelectedAnim is not null)
            SelectedAnim.Label = GetLabel(Editor.CurrentAnim);
    }

    partial void OnSelectedAnimChanged(AnimListItem? value)
    {
        // An empty selection keeps the current animation.
        if (_isRebuilding || value is null)
            return;

        Show(value.Node);
        Editor.CheckAnimationIntegrity(value.Node.WadAnimation);
    }

    // The filter only changes what the list shows: the current animation, a number that is being typed and the timeline stay as they are.
    partial void OnFilterTextChanged(string value)
    {
        Selection.KeepWhile(() =>
        {
            ShowMatchingAnimations();

            _isRebuilding = true;
            SelectedAnim = Animations.FirstOrDefault(row => ReferenceEquals(row.Node, Editor.CurrentAnim));
            _isRebuilding = false;
        });

        _timeline.UpdateStatus();
    }

    private void ShowMatchingAnimations()
    {
        var filter = AnimationListFilter.Parse(FilterText, Editor.Wad.GameVersion, Editor.Moveable.Id.TypeId);

        _isRebuilding = true;

        try
        {
            Animations.ReplaceAll(Editor.Animations.Where((node, index) => filter.IsMatch(index, node.WadAnimation)).Select(CreateRow));
        }
        finally
        {
            _isRebuilding = false;
        }
    }

    // An undo step shows the animation that it changed, also when the filter hides it.
    private AnimListItem? FindOrUnfilter(AnimationNode animation)
    {
        if (Animations.All(row => row.Node.Index != animation.Index))
            FilterText = string.Empty;

        return Animations.FirstOrDefault(row => row.Node.Index == animation.Index);
    }

    private static AnimListItem CreateRow(AnimationNode node)
        => new(node, GetLabel(node));

    private static string GetLabel(AnimationNode node)
        => "(" + node.Index + ") " + node.WadAnimation.Name;
}
