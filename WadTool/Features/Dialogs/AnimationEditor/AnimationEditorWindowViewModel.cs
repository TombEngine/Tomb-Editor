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
    private static string L(string key) => AppLocalization.Instance["WadTool.AnimationEditor." + key];

    private static string L(string key, params object[] args) => string.Format(L(key), args);

    private readonly WadMoveableId _moveableId;
    private readonly AnimationEditor _editor;
    private readonly AnimationListEdits _listEdits;
    private readonly IReferenceLevelService _referenceLevel;
    private readonly IMessenger _messenger;
    private readonly EditorToolWindows _toolWindows;

    internal AnimationEditor Editor => _editor;

    private PanelRenderingAnimationEditor? _panel;
    private AnimationTrackBar? _timeline;
    private BezierCurveEditor? _bezier;
    private DispatcherTimer? _playTimer;
    private readonly Stopwatch _playClock = Stopwatch.StartNew();
    private TimeSpan _playNextTick;
    private bool _allowUpdate = true;
    private bool _rebuildingList;
    private bool _undoPossible;
    private bool _redoPossible;
    private int _frameCount;

    private readonly PopUpInfo _popup = new();

    // Chained playback / blend / sound state.
    private static readonly int _gridRecoveryWaitInterval = 30 * 2;
    private static readonly float _gridRecoveryStep = 1 / (30 * 0.5f);

    private int _chainedIncomingAnimation = -1;
    private int _chainedIncomingFrame = -1;
    private TombLib.VectorInt2 _chainedIncomingFrameRange = -TombLib.VectorInt2.One;
    private int _chainedSetPosRecoveryCount;
    private float _gridRecoveryCount;
    private int _chainedInitialAnim;
    private int _chainedInitialCursorPos;
    private TombLib.VectorInt2 _chainedInitialSelection;
    private readonly AnimBlendPreviewState _blendState = new();
    private readonly AnimationSoundPreview _sounds = new();

    private bool _isSaved = true;
    [ObservableProperty] private string _statusText = string.Empty;
    [ObservableProperty] private bool _isPlaying;
    [ObservableProperty] private bool _hasBlending;
    [ObservableProperty] private bool _hasRootMotion;
    [ObservableProperty] private bool _hasSkinnedMeshes;
    [ObservableProperty] private AnimListItem? _selectedAnim;

    // Editable animation properties.
    [ObservableProperty] private string _animName = string.Empty;
    [ObservableProperty] private double _frameRate;
    [ObservableProperty] private double _endFrame;
    [ObservableProperty] private double _nextAnimation;
    [ObservableProperty] private double _nextFrame;
    [ObservableProperty] private double _startVertVel;
    [ObservableProperty] private double _endVertVel;
    [ObservableProperty] private double _startHorVel;
    [ObservableProperty] private double _endHorVel;
    [ObservableProperty] private double _blendFrameCount;
    [ObservableProperty] private string _stateIdText = string.Empty;
    [ObservableProperty] private string _stateIdToolTip = string.Empty;
    [ObservableProperty] private string? _selectedStateName;

    // Per-bone transform + bounding box.
    [ObservableProperty] private string _transformHeader = "Transform";
    [ObservableProperty] private int _transformModeIndex;
    [ObservableProperty] private double _rotationX, _rotationY, _rotationZ;
    [ObservableProperty] private double _translationX, _translationY, _translationZ;
    [ObservableProperty] private double _bBoxMinX, _bBoxMinY, _bBoxMinZ, _bBoxMaxX, _bBoxMaxY, _bBoxMaxZ;
    [ObservableProperty] private MeshBoneItem? _selectedBoneItem;

    // Root motion (TEN), blend preset, transport toggles.
    [ObservableProperty] private bool _rootPosX, _rootPosY, _rootPosZ, _rootRotX, _rootRotY, _rootRotZ;
    [ObservableProperty] private int _blendPresetIndex = -1;
    [ObservableProperty] private bool _chainPlayback;
    [ObservableProperty] private bool _soundPreview;
    [ObservableProperty] private string _soundConditionLabel = "Land";
    [ObservableProperty] private string _soundConditionToolTip = string.Empty;

    // View / config toggles.
    [ObservableProperty] private bool _scrollGrid;
    [ObservableProperty] private bool _restoreGridHeight;
    [ObservableProperty] private bool _smoothAnimation;
    [ObservableProperty] private bool _showGizmo;
    [ObservableProperty] private bool _showGrid;
    [ObservableProperty] private bool _showCollisionBox;
    [ObservableProperty] private bool _showSkin;

    [ObservableProperty] private bool _roomsEnabled;
    [ObservableProperty] private object? _selectedRoomItem;
    [ObservableProperty] private double _growX, _growY, _growZ;

    public RangeObservableCollection<AnimListItem> Animations { get; } = new();
    public ObservableCollection<MeshBoneItem> Bones { get; } = new();
    public ObservableCollection<object> Rooms { get; } = new();

    /// <summary>Gets the known state names of the edited moveable, used for the State field suggestions and drop-down list.</summary>
    public List<string> StateNames { get; } = new();

    // A separate list for the State drop-down: the suggestion box filters the shared default view of StateNames.
    public List<string> StateNameChoices { get; } = new();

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
        _referenceLevel = referenceLevel;
        _messenger = messenger;
        _toolWindows = EditorToolWindows.Of(session);
        Configuration = configuration;
        ListSelection = new AnimationListSelection(Animations, () => SelectedAnim is not null);
        _editor = new AnimationEditor(session, configuration, referenceLevel, Notifications, _moveableId);
        _listEdits = new AnimationListEdits(_editor, ListSelection);
        Title = "Animation editor - " + _editor.Moveable.Id.ToString(_editor.Wad.GameVersion);

        // Max state value in TR5 was 137 but just in case.
        for (uint i = 0; i < AnimationListFilter.MaxStateId; i++)
        {
            var name = TrCatalog.GetStateName(_editor.Wad.GameVersion, _editor.Moveable.Id.TypeId, i);

            if (!name.Contains("Unknown"))
            {
                StateNames.Add(name);
                StateNameChoices.Add(name);
            }
        }
    }

    /// <summary>Called by the window once the hosted controls exist.</summary>
    public void AttachControls(PanelRenderingAnimationEditor panel, AnimationTrackBar timeline, BezierCurveEditor bezier)
    {
        _panel = panel;
        _timeline = timeline;
        _bezier = bezier;

        panel.InitializeRendering(_editor, Configuration, WadAnimationPoses.GetSkin(_editor.Wad, _editor.Wad.Moveables[_moveableId]));

        _playTimer = new DispatcherTimer(DispatcherPriority.Input) { Interval = PlayStep };
        _playTimer.Tick += (_, _) => OnPlayTimerTick();

        panel.MeshSelected += OnMeshSelected;
        panel.GizmoPicked += (_, _) => { OnTransformTargetChanged(); SetSaved(false); };
        // The signals of the parts of this editor come on its own messenger; a change of the reference level comes on the messenger of the program.
        _editor.Messenger.Register<AnimationEditorWindowViewModel, AnimationChangedMessage>(this, static (vm, message) => vm.OnAnimationChanged(message));
        _editor.Messenger.Register<AnimationEditorWindowViewModel, AnimationListChangedMessage>(this, static (vm, message) => vm.OnAnimationListChanged(message));
        _editor.Messenger.Register<AnimationEditorWindowViewModel, CurrentAnimationChangedMessage>(this, static (vm, _) => vm.OnCurrentAnimationChanged());
        _editor.Messenger.Register<AnimationEditorWindowViewModel, AnimCommandsPreviewedMessage>(this, static (vm, _) => vm._timeline?.Invalidate());
        _editor.Messenger.Register<AnimationEditorWindowViewModel, UndoStackChangedMessage>(this, static (vm, message) => vm.OnUndoStackChanged(message));
        _editor.Messenger.Register<AnimationEditorWindowViewModel, StateChangePlayedMessage>(this, static (vm, message) => vm.OnStateChangePlayed(message));
        _messenger.Register<AnimationEditorWindowViewModel, ReferenceLevelChangedMessage>(this, static (vm, _) => vm.UpdateReferenceLevel());
        _editor.UndoManager.MessageSent += OnUndoMessageSent;
        Notifications.Posted += OnNotificationPosted;

        WadRules rules = EngineSpec.OfOrUnknown(_editor.Wad.GameVersion).Wads;

        HasBlending = rules.HasAnimationBlending;
        HasRootMotion = rules.HasRootMotion;
        HasSkinnedMeshes = rules.HasSkinnedMeshes;

        if (!AnimationSoundPreview.HasLiquidConditions(_editor.Wad.GameVersion) && Configuration.AnimationEditor_SoundPreviewType > SoundPreviewType.Water)
            Configuration.AnimationEditor_SoundPreviewType = SoundPreviewType.Land;

        _allowUpdate = false;
        ChainPlayback = Configuration.AnimationEditor_ChainPlayback;
        SoundPreview = Configuration.AnimationEditor_SoundPreview && _referenceLevel.Level is not null;
        UpdateSoundCondition();
        ScrollGrid = Configuration.AnimationEditor_ScrollGrid;
        RestoreGridHeight = Configuration.AnimationEditor_RecoverGridAfterPositionChange;
        SmoothAnimation = Configuration.AnimationEditor_SmoothAnimation;
        ShowGizmo = Configuration.AnimationEditor_ShowGizmo;
        ShowGrid = Configuration.AnimationEditor_ShowGrid;
        ShowCollisionBox = Configuration.AnimationEditor_ShowCollisionBox;
        ShowSkin = Configuration.AnimationEditor_ShowSkin;
        _allowUpdate = true;

        Bones.Clear();
        for (int i = 0; i < panel.Model.Bones.Count; i++)
            Bones.Add(new MeshBoneItem(i, panel.Model.Bones[i].Name));

        UpdateReferenceLevel();

        RebuildAnimationsList();
        if (Animations.Count > 0)
            SelectedAnim = Animations[0];

        // The WinForms grid selects its first row on load, which selects the root mesh and draws its gizmo.
        if (Bones.Count > 0)
            SelectedBoneItem = Bones[0];

        // Nothing edited yet, whatever the initial selection raised.
        SetSaved(true);
    }

    public void Detach()
    {
        if (_playTimer is not null) _playTimer.Stop();
        _editor.Messenger.UnregisterAll(this);
        _messenger.UnregisterAll(this);
        _editor.UndoManager.MessageSent -= OnUndoMessageSent;
        Notifications.Posted -= OnNotificationPosted;
        _popup.Dispose();
    }

    // Another bone, gizmo or animation: the transform fields are read again, and the next edit pushes an undo step of its own.
    private void OnTransformTargetChanged()
    {
        _editor.Edit.End();
        UpdateTransformUI();
    }

    private void OnMeshSelected(object? sender, AnimationMeshSelectedEventArgs e)
    {
        OnTransformTargetChanged();

        // Sync the bone list selection to the 3D-picked mesh.
        int index = e.Mesh is null ? -1 : e.Model.Meshes.IndexOf(e.Mesh);
        var item = Bones.FirstOrDefault(b => b.Index == index);
        if (!ReferenceEquals(item, SelectedBoneItem))
        {
            bool prev = _allowUpdate;
            _allowUpdate = false; // avoid re-driving panel selection
            SelectedBoneItem = item;
            _allowUpdate = prev;
        }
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
        SetSaved(false);
    }

    private void OnStateChangePlayed(StateChangePlayedMessage message)
    {
        if (_playTimer is null || !_playTimer.IsEnabled || !Configuration.AnimationEditor_ChainPlayback)
            return;

        _chainedIncomingAnimation = message.NextAnimation;
        _chainedIncomingFrame = message.NextFrame;
        _chainedIncomingFrameRange = message.FrameRange;
        _blendState.SetPendingBlend(message.BlendFrames, message.BlendCurve);
    }

    private void OnNotificationPosted(Notification notification)
        => ShowPopup(notification.Text, notification.Type);

    // The undo stack tells why it ignored an undo or a redo of this editor.
    private void OnUndoMessageSent(object? sender, UndoManager.UndoManagerMessageEventArgs e)
        => ShowPopup(e.Message, PopupType.Warning);

    /// <summary>A click on the animation list resets the chained playback start and the grid position.</summary>
    public void ResetChainedPlaybackStart()
    {
        if (_editor.CurrentAnim is null || SelectedAnim is null)
            return;

        _chainedInitialAnim = _editor.CurrentAnim.Index;
        _chainedInitialCursorPos = 0;
        _chainedInitialSelection = new TombLib.VectorInt2();

        if (_panel is not null)
            _panel.GridPosition = System.Numerics.Vector3.Zero;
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
        _allowUpdate = false;
        if (node is not null)
        {
            AnimName = node.WadAnimation.Name;
            FrameRate = node.WadAnimation.FrameRate;
            EndFrame = node.WadAnimation.EndFrame;
            NextAnimation = node.WadAnimation.NextAnimation;
            NextFrame = node.WadAnimation.NextFrame;
            StartVertVel = node.WadAnimation.StartVelocity;
            EndVertVel = node.WadAnimation.EndVelocity;
            StartHorVel = node.WadAnimation.StartLateralVelocity;
            EndHorVel = node.WadAnimation.EndLateralVelocity;
            BlendFrameCount = node.WadAnimation.BlendFrameCount;
            StateIdText = GetStateDisplayText(node.WadAnimation.StateId);
            StateIdToolTip = "State ID = " + node.WadAnimation.StateId;
            if (_bezier is not null) _bezier.Value = node.WadAnimation.BlendCurve;
            BlendPresetIndex = -1;

            RootPosX = node.WadAnimation.RootMotion.TranslationX;
            RootPosY = node.WadAnimation.RootMotion.TranslationY;
            RootPosZ = node.WadAnimation.RootMotion.TranslationZ;
            RootRotX = node.WadAnimation.RootMotion.RotationX;
            RootRotY = node.WadAnimation.RootMotion.RotationY;
            RootRotZ = node.WadAnimation.RootMotion.RotationZ;
        }
        else if (_bezier is not null)
            _bezier.Value = BezierCurve2.Linear.Clone(); // The curve of an animation that is gone must not change any more.

        _timeline.Animation = node;

        OnKeyframesListChanged();

        if (!sameAnimSameSize)
        {
            if (!IsPlaying)
                _timeline.Value = 0;
            SelectFrame();
            _timeline.ResetSelection();
        }
        _allowUpdate = true;

        if (node?.DirectXAnimation.KeyFrames.Count > 0)
            _panel.Model.BuildAnimationPose(_editor.CurrentKeyFrame);

        // Continue scrolling the grid if we're in chain playback mode.
        if (!(Configuration.AnimationEditor_ChainPlayback && IsPlaying))
            _panel.GridPosition = Vector3.Zero;

        _panel.Invalidate();

        UpdateStatusLabel();

        if (_editor.CurrentAnim is not null)
            _editor.Messenger.Send(new CurrentAnimationChangedMessage(previousAnim, _editor.CurrentAnim));
    }

    /// <summary>Returns the state name shown in the State field, or the raw number if the state has no known name.</summary>
    private string GetStateDisplayText(int stateId)
    {
        var name = TrCatalog.GetStateName(_editor.Wad.GameVersion, _editor.Moveable.Id.TypeId, (uint)stateId);
        return StateNames.Contains(name) ? name : stateId.ToString();
    }

    /// <summary>Called by the window when the timeline cursor changes.</summary>
    public void OnTimelineValueChanged() => SelectFrame();

    private void SelectFrame(float k = -1)
    {
        if (_panel is null || _timeline is null || !_editor.ValidAnimationAndFrames)
            return;

        int frameIndex = _timeline.Value;
        var keyFrames = _editor.CurrentAnim.DirectXAnimation.KeyFrames;
        if (frameIndex >= keyFrames.Count)
            frameIndex = keyFrames.Count - 1;

        _editor.CurrentFrameIndex = frameIndex;

        if (k > 0)
        {
            int nextIndex = frameIndex < keyFrames.Count - 1 ? frameIndex + 1 : frameIndex;
            k = Math.Min(k, 1);
            _panel.Model.BuildAnimationPose(keyFrames[frameIndex], keyFrames[nextIndex], k);
        }
        else
        {
            _panel.Model.BuildAnimationPose(keyFrames[frameIndex]);
            OnKeyframesListChanged();
            UpdateTransformUI();
        }

        _panel.Invalidate();
        PreviewSounds();
        UpdateStatusLabel();
    }

    /// <summary>Reads the current keyframe's per-bone rotation/translation + bounding box into the UI.</summary>
    private void UpdateTransformUI()
    {
        if (_panel is null || _editor.CurrentKeyFrame is null)
            return;

        _allowUpdate = false;
        int meshIndex = _panel.SelectedMesh is null ? 0 : _panel.Model.Meshes.IndexOf(_panel.SelectedMesh);

        RotationX = TombLib.MathC.RadToDeg(_editor.CurrentKeyFrame.Rotations[meshIndex].X);
        RotationY = TombLib.MathC.RadToDeg(_editor.CurrentKeyFrame.Rotations[meshIndex].Y);
        RotationZ = TombLib.MathC.RadToDeg(_editor.CurrentKeyFrame.Rotations[meshIndex].Z);
        TranslationX = _editor.CurrentKeyFrame.Translations[0].X;
        TranslationY = _editor.CurrentKeyFrame.Translations[0].Y;
        TranslationZ = _editor.CurrentKeyFrame.Translations[0].Z;
        if (TransformModeIndex < 0) TransformModeIndex = 0;

        BBoxMinX = _editor.CurrentKeyFrame.BoundingBox.Minimum.X;
        BBoxMinY = _editor.CurrentKeyFrame.BoundingBox.Minimum.Y;
        BBoxMinZ = _editor.CurrentKeyFrame.BoundingBox.Minimum.Z;
        BBoxMaxX = _editor.CurrentKeyFrame.BoundingBox.Maximum.X;
        BBoxMaxY = _editor.CurrentKeyFrame.BoundingBox.Maximum.Y;
        BBoxMaxZ = _editor.CurrentKeyFrame.BoundingBox.Maximum.Z;

        var boneName = _panel.Model.Bones[meshIndex].Name;
        if (string.IsNullOrEmpty(boneName)) boneName = "Bone " + meshIndex;
        TransformHeader = "Transform (" + boneName + ")";
        _allowUpdate = true;
    }

    /// <summary>Called by the window when the timeline selection changes (drives bounding-box range edits).</summary>
    public void OnTimelineSelectionChanged()
    {
        if (_timeline is null) return;
        _editor.Selection = _timeline.SelectionIsEmpty ? new TombLib.VectorInt2(-1, -1) : _timeline.Selection;
        UpdateStatusLabel();
    }

    private bool ValidAnim() => _allowUpdate && _editor.ValidAnimationAndFrames;

    // Called before a parameter of the animation changes. The changes of one field are one undo step until the edit of the field ends.
    private void PushUndoOnce([CallerMemberName] string field = "")
        => _editor.Edit.Push(field, () => new AnimationParametersUndoInstance(_editor, _editor.CurrentAnim));

    private void AfterParameterChange()
    {
        _timeline?.Invalidate();
        _panel?.Invalidate();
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

        if (_isSaved)
            return true;

        var result = UserDialogs.Show(Owner, L("MsgUnsavedChanges"),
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
        if (_playTimer is not null)
            _playTimer.Stop();

        // A tool window that closes without its OK puts back what it changed, which the save must not keep, so the tool windows close first.
        _toolWindows.CloseAll();

        if (DialogResult == true)
            _editor.SaveChanges();
    }
}
