#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Windows.Threading;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Types;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.WPF;
using TombLib.WPF.CustomControls;
using TombLib.WPF.Dialogs;
using WadTool.Controls;
using WadTool.Editors;
using WadTool.Features.Dialogs.AnimEditor.UndoSteps;
using WadTool.Notifications;
using WadTool.Operations;
using WadTool.Services;
using WadTool.Sessions;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>Coordinates animation editing, playback and native WPF viewport tools.</summary>
public partial class AnimationEditorWindowViewModel : DialogViewModel
{
    private readonly WadMoveableId _moveableId;
    private readonly AnimationEditor _editor;
    private readonly AnimationEditorContext _context;
    private readonly AnimationListEdits _listEdits;
    private readonly IMessenger _messenger;
    private readonly EditorToolWindows _toolWindows;

    internal AnimationEditor Editor => _editor;

    private PanelRenderingAnimationEditor? _panel;
    private AnimationTrackBar? _timeline;
    private bool _rebuildingList;
    private bool _undoPossible;
    private bool _redoPossible;

    [ObservableProperty] private bool _hasBlending;
    [ObservableProperty] private bool _hasRootMotion;
    [ObservableProperty] private bool _hasSkinnedMeshes;
    [ObservableProperty] private AnimListItem? _selectedAnim;

    public RangeObservableCollection<AnimListItem> Animations { get; } = new();

    /// <summary>Gets what the 3D view draws and how the playback moves it.</summary>
    public AnimationEditorViewOptions ViewOptions { get; }

    /// <summary>Gets the sound preview.</summary>
    public AnimationEditorSounds Sounds { get; }

    /// <summary>Gets the parameters of the current animation.</summary>
    public AnimationEditorParameters Parameters { get; }

    /// <summary>Gets the numbers of the key frame at the cursor.</summary>
    public AnimationEditorKeyFrame KeyFrame { get; }

    /// <summary>Gets the bones.</summary>
    public AnimationEditorSkeleton Skeleton { get; }

    /// <summary>Gets the bounding box tools.</summary>
    public AnimationEditorBoundingBox BoundingBox { get; }

    /// <summary>Gets the cursor and the selection of the timeline, with the frame that they stand for.</summary>
    public AnimationEditorTimeline Timeline { get; }

    /// <summary>Gets the playback.</summary>
    public AnimationEditorPlayback Playback { get; }

    /// <summary>Raised when the animation name field should receive keyboard focus, e.g. after adding a new animation.</summary>
    public event EventHandler? NameFocusRequested;

    /// <summary>Gets the application configuration (used by the window to persist its placement).</summary>
    public WadTool.Configuration Configuration { get; }

    /// <summary>Gets the notifications of the editor, which it shows as a popup over the 3D view.</summary>
    public NotificationService Notifications { get; } = new();

    /// <summary>Initializes the editor of the moveable that is the target of its session; the messenger of the program announces a change of the reference level.</summary>
    public AnimationEditorWindowViewModel(EditorSession session, WadTool.Configuration configuration, IReferenceLevelService referenceLevel, IMessenger messenger)
    {
        _moveableId = (WadMoveableId)((WadObjectTarget)session.Target).Id;
        _messenger = messenger;
        _toolWindows = EditorToolWindows.Of(session);
        Configuration = configuration;
        ListSelection = new AnimationListSelection(Animations, () => SelectedAnim is not null);
        _editor = new AnimationEditor(session, configuration, referenceLevel, Notifications, _moveableId);
        _listEdits = new AnimationListEdits(_editor, ListSelection);
        _context = new AnimationEditorContext(_editor, Notifications);
        _context.SavedChanged += OnSavedChanged;
        ViewOptions = new AnimationEditorViewOptions(_context);
        Sounds = new AnimationEditorSounds(_context, referenceLevel);
        Parameters = new AnimationEditorParameters(_context);
        Parameters.Renamed += UpdateSelectedLabel;

        // The playback blends two animations into a pose that is no key frame, whose numbers cannot be typed.
        var blend = new AnimBlendPreviewState();

        KeyFrame = new AnimationEditorKeyFrame(_context, blend);
        Skeleton = new AnimationEditorSkeleton(_context, KeyFrame);
        BoundingBox = new AnimationEditorBoundingBox(_context, Skeleton, KeyFrame);
        Timeline = new AnimationEditorTimeline(_context, Parameters, KeyFrame, Sounds);
        Playback = new AnimationEditorPlayback(_context, Timeline, blend) { ShowAnimation = index => SelectAnimByIndex(index) };
        ShowTitle();
    }

    /// <summary>Called by the window once the hosted controls exist.</summary>
    public void AttachControls(PanelRenderingAnimationEditor panel, AnimationTrackBar timeline, BezierCurveEditor bezier)
    {
        _panel = panel;
        _timeline = timeline;
        _context.Attach(panel, timeline);
        Parameters.Attach(bezier);

        panel.InitializeRendering(_editor, Configuration, WadAnimationPoses.GetSkin(_editor.Wad, _editor.Wad.Moveables[_moveableId]));

        Playback.Attach();
        panel.MeshSelected += OnMeshSelected;
        panel.GizmoPicked += (_, _) => { OnTransformTargetChanged(); _context.IsSaved = false; };
        // The signals of the parts of this editor come on its own messenger; a change of the reference level comes on the messenger of the program.
        _editor.Messenger.Register<AnimationEditorWindowViewModel, AnimationChangedMessage>(this, static (vm, message) => vm.OnAnimationChanged(message));
        _editor.Messenger.Register<AnimationEditorWindowViewModel, AnimationListChangedMessage>(this, static (vm, message) => vm.OnAnimationListChanged(message));
        _editor.Messenger.Register<AnimationEditorWindowViewModel, CurrentAnimationChangedMessage>(this, static (vm, _) => vm.OnCurrentAnimationChanged());
        _editor.Messenger.Register<AnimationEditorWindowViewModel, AnimCommandsPreviewedMessage>(this, static (vm, _) => vm._timeline?.Invalidate());
        _editor.Messenger.Register<AnimationEditorWindowViewModel, UndoStackChangedMessage>(this, static (vm, message) => vm.OnUndoStackChanged(message));
        _editor.Messenger.Register<AnimationEditorWindowViewModel, StateChangePlayedMessage>(this, static (vm, message) => vm.Playback.FollowStateChange(message));
        _messenger.Register<AnimationEditorWindowViewModel, ReferenceLevelChangedMessage>(this, static (vm, _) => vm.Sounds.UpdateReferenceLevel());
        _editor.UndoManager.MessageSent += OnUndoMessageSent;
        Notifications.Posted += OnNotificationPosted;

        WadRules rules = EngineSpec.OfOrUnknown(_editor.Wad.GameVersion).Wads;

        HasBlending = rules.HasAnimationBlending;
        HasRootMotion = rules.HasRootMotion;
        HasSkinnedMeshes = rules.HasSkinnedMeshes;

        Sounds.ReadCondition();
        Playback.ReadConfiguration();
        ViewOptions.Read();
        Skeleton.Read(panel.Model);
        Sounds.UpdateReferenceLevel();

        RebuildAnimationsList();
        if (Animations.Count > 0)
            SelectedAnim = Animations[0];

        // The WinForms grid selects its first row on load, which selects the root mesh and draws its gizmo.
        if (Skeleton.Bones.Count > 0)
            Skeleton.SelectedBoneItem = Skeleton.Bones[0];

        // Nothing edited yet, whatever the initial selection raised.
        _context.IsSaved = true;
    }

    public void Detach()
    {
        Playback.StopTimer();
        _editor.Messenger.UnregisterAll(this);
        _messenger.UnregisterAll(this);
        _editor.UndoManager.MessageSent -= OnUndoMessageSent;
        Notifications.Posted -= OnNotificationPosted;
        _context.ClosePopup();
    }

    // Another bone, gizmo or animation: the transform fields are read again, and the next edit pushes an undo step of its own.
    private void OnTransformTargetChanged()
    {
        _editor.Edit.End();
        KeyFrame.Read();
    }

    private void OnMeshSelected(object? sender, AnimationMeshSelectedEventArgs e)
    {
        OnTransformTargetChanged();
        Skeleton.Follow(e);
    }

    private void OnAnimationChanged(AnimationChangedMessage message)
    {
        OnCurrentAnimationChanged();
        ReplaceAnimationItem(message.Animation, message.Focus);
    }

    private void OnCurrentAnimationChanged()
    {
        OnTransformTargetChanged();
        _timeline?.Invalidate();
    }

    private void OnUndoStackChanged(UndoStackChangedMessage message)
    {
        _undoPossible = message.UndoPossible;
        _redoPossible = message.RedoPossible;
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        _context.IsSaved = false;
    }

    private void OnNotificationPosted(Notification notification)
        => _context.ShowPopup(notification.Text, notification.Type);

    // The undo stack tells why it ignored an undo or a redo of this editor.
    private void OnUndoMessageSent(object? sender, UndoManager.UndoManagerMessageEventArgs e)
        => _context.ShowPopup(e.Message, PopupType.Warning);

    /// <summary>A click on the animation list resets the chained playback start and the grid position.</summary>
    public void ResetChainedPlaybackStart()
    {
        if (_editor.CurrentAnim is null || SelectedAnim is null)
            return;

        Playback.RestartAtCurrentAnimation();
    }

    partial void OnSelectedAnimChanged(AnimListItem? value)
    {
        // An empty selection keeps the current animation.
        if (_rebuildingList || value is null)
            return;

        SelectAnimation(value.Node);
        _editor.CheckAnimationIntegrity(value.Node.WadAnimation);
    }

    private void SelectAnimation(AnimationNode? node)
    {
        if (_timeline is null || _panel is null)
            return;

        bool sameAnimSameSize = _editor.CurrentAnim is not null && node is not null && _editor.CurrentAnim.Index == node.Index &&
            _editor.CurrentAnim.DirectXAnimation.KeyFrames.Count == node.DirectXAnimation.KeyFrames.Count;

        var previousAnim = _editor.CurrentAnim;
        _editor.CurrentAnim = node;

        _editor.Edit.End();
        Parameters.Read(node);
        _timeline.Animation = node;

        Timeline.ReadKeyFrames();

        if (!sameAnimSameSize)
        {
            if (!Playback.IsPlaying)
                _timeline.Value = 0;
            Timeline.SelectFrame();
            _timeline.ResetSelection();
        }

        if (node?.DirectXAnimation.KeyFrames.Count > 0)
            _panel.Model.BuildAnimationPose(_editor.CurrentKeyFrame);

        // Continue scrolling the grid if we're in chain playback mode.
        if (!(Configuration.AnimationEditor_ChainPlayback && Playback.IsPlaying))
            _panel.GridPosition = Vector3.Zero;

        _panel.Invalidate();

        Timeline.UpdateStatus();

        if (_editor.CurrentAnim is not null)
            _editor.Messenger.Send(new CurrentAnimationChangedMessage(previousAnim, _editor.CurrentAnim));
    }

    /// <summary>Clears the mesh, bone list and timeline selections (Escape).</summary>
    public void ClearSelections()
    {
        if (_panel is not null)
        {
            _panel.SelectedMesh = null;
            KeyFrame.Read();
            _panel.Invalidate();
        }

        Skeleton.SelectedBoneItem = null;
        _timeline?.ResetSelection();
    }

    [RelayCommand]
    private void Ok()
    {
        _toolWindows.AcceptOpenChanges();
        RequestClose(true);
    }

    [RelayCommand]
    private void Cancel()
    {
        // Like closing the window, cancel asks what to do with unsaved changes.
        if (CanClose())
            RequestClose(DialogResult == true);
    }

    /// <summary>
    /// Asks what to do with unsaved changes and keeps the window open when the user chooses to continue editing.
    /// </summary>
    public override bool CanClose()
    {
        if (DialogResult == true)
            return true;

        // What is saved in a tool window is a change of the animations, which the next question is about.
        if (!_toolWindows.AskAboutOpenChanges())
            return false;

        if (_context.IsSaved)
            return true;

        var result = UserDialogs.Show(_context.Owner, AnimationEditorContext.Localize("MsgUnsavedChanges"),
            "Confirm", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

        switch (result)
        {
            case MessageBoxOutcome.Yes:
                RecordResult(true);
                return true;

            case MessageBoxOutcome.No:
                RecordResult(false);
                return true;

            default:
                return false;
        }
    }

    /// <summary>Stops the playback, closes the tool windows of the editor and saves the changes of an accepted editor, whichever way the window closed.</summary>
    public override void OnClosed()
    {
        Playback.StopTimer();

        // A tool window that closes without its OK puts back what it changed, which the save must not keep, so the tool windows close first.
        _toolWindows.CloseAll();

        if (DialogResult == true)
            _editor.SaveChanges();
    }
}
