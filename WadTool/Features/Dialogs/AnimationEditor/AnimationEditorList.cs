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

    /// <summary>A click on the animation list resets the chained playback start and the grid position.</summary>
    public void OnClicked()
    {
        if (Editor.CurrentAnim is null || SelectedAnim is null)
            return;

        _playback.RestartAtCurrentAnimation();
    }

    internal void Show(AnimationNode? node)
    {
        if (_context.TrackBar is not { } trackBar || _context.Panel is not { } panel)
            return;

        bool sameAnimSameSize = Editor.CurrentAnim is not null && node is not null && Editor.CurrentAnim.Index == node.Index &&
            Editor.CurrentAnim.DirectXAnimation.KeyFrames.Count == node.DirectXAnimation.KeyFrames.Count;

        var previousAnim = Editor.CurrentAnim;
        Editor.CurrentAnim = node;

        Editor.Edit.End();
        _parameters.Read(node);
        trackBar.Animation = node;

        _timeline.ReadKeyFrames();

        if (!sameAnimSameSize)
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

        if (Editor.CurrentAnim is not null)
            Editor.Messenger.Send(new CurrentAnimationChangedMessage(previousAnim, Editor.CurrentAnim));
    }

    internal bool Show(int index)
    {
        var item = Animations.FirstOrDefault(a => a.Node.Index == index);

        if (item is null)
        {
            // Animation is hidden by the list filter, so jump to it directly.
            var node = Editor.Animations.FirstOrDefault(a => a.Index == index);

            if (node is null)
                return false;

            SelectedAnim = null;
            Show(node);
            return true;
        }

        if (!ReferenceEquals(item, SelectedAnim))
            SelectedAnim = item;

        return true;
    }

    /// <summary>Adds the row of a new animation, which the filter does not hide yet, and shows the animation.</summary>
    /// <param name="node">The animation.</param>
    internal void AddRow(AnimationNode node)
    {
        var item = new AnimListItem(node, GetLabel(node));
        Animations.Add(item);
        SelectedAnim = item;
    }

    /// <summary>Rebuilds the animation list after the animations changed and keeps the current animation, or selects another one when it is gone.</summary>
    internal void Rebuild()
    {
        ShowMatchingAnimations();

        if (Editor.Animations.Count == 0)
            Show(null);
        else if (Editor.CurrentAnim is { } current && Editor.Animations.Contains(current))
            SelectedAnim = Animations.FirstOrDefault(item => ReferenceEquals(item.Node, current));
        else if (Animations.Count > 0)
            SelectedAnim = Animations.FirstOrDefault(item => item.Node.Index == Editor.CurrentAnim?.Index) ?? Animations[0];
        else if (Editor.CurrentAnim is not null)
        {
            // The filter hides every animation that is left, and the current one was deleted: an edit of it would come back over another one with the undo.
            FilterText = string.Empty;
            Rebuild();
            return;
        }

        _timeline.UpdateStatus();
    }

    // An undo step put the list back, and shows the animation that was the current one then.
    internal void Restore(AnimationListChangedMessage message)
    {
        ShowMatchingAnimations();

        if (message.Current is null)
            Show(null);
        else
            SelectedAnim = FindOrUnfilter(message.Current);

        Selection.Select(message.Selected);
        _timeline.UpdateStatus();
    }

    /// <summary>Handles an animation replaced by undo/redo: swaps the list item for the new node and optionally selects it.</summary>
    internal void Replace(AnimationNode animation, bool focus)
    {
        var item = focus ? FindOrUnfilter(animation) : Animations.FirstOrDefault(entry => entry.Node.Index == animation.Index);

        if (item is null)
            return;

        var oldNode = item.Node;
        var cursorPosition = -1;

        if (_context.TrackBar is { } bar &&
            animation.DirectXAnimation.KeyFrames.Count == oldNode.DirectXAnimation.KeyFrames.Count &&
            animation.WadAnimation.FrameRate == oldNode.WadAnimation.FrameRate)
            cursorPosition = bar.Value;

        var newItem = new AnimListItem(animation, GetLabel(animation));
        var wasSelected = ReferenceEquals(item, SelectedAnim);
        var index = Animations.IndexOf(item);

        _isRebuilding = true;

        try
        {
            Animations[index] = newItem;

            if (wasSelected)
                SelectedAnim = newItem;
        }
        finally
        {
            _isRebuilding = false;
        }

        if (focus)
        {
            if (ReferenceEquals(SelectedAnim, newItem))
                Show(animation);
            else
                SelectedAnim = newItem;

            if (_context.TrackBar is { } trackBar)
                trackBar.Value = cursorPosition != -1 ? cursorPosition : trackBar.Minimum;

            _keyFrame.Read();
        }

        _context.IsSaved = false;
    }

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
            SelectedAnim = Animations.FirstOrDefault(item => ReferenceEquals(item.Node, Editor.CurrentAnim));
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
            Animations.ReplaceAll(Editor.Animations.Where((node, index) => filter.IsMatch(index, node.WadAnimation)).Select(static node => new AnimListItem(node, GetLabel(node))));
        }
        finally
        {
            _isRebuilding = false;
        }
    }

    // An undo step shows the animation that it changed, also when the filter hides it.
    private AnimListItem? FindOrUnfilter(AnimationNode animation)
    {
        if (Animations.All(item => item.Node.Index != animation.Index))
            FilterText = string.Empty;

        return Animations.FirstOrDefault(item => item.Node.Index == animation.Index);
    }

    private static string GetLabel(AnimationNode node) => "(" + node.Index + ") " + node.WadAnimation.Name;
}
