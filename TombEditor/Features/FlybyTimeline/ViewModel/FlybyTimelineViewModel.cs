#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows.Threading;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Features.FlybyTimeline.Preview;
using TombEditor.Features.FlybyTimeline.Sequence;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Viewport;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.WPF;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.FlybyTimeline.ViewModel;

/// <summary>
/// Main view model for the Flyby Sequence Manager window.
/// Delegates data operations to FlybySequenceHelper and preview to FlybyPreviewController.
/// </summary>
internal partial class FlybyTimelineViewModel : ObservableObject
{
    [Flags]
    private enum SelectionUpdateBehavior
    {
        None = 0,
        SyncEditorSelection = 1 << 0,
        RestoreSelectedCameraState = 1 << 1,
        RefreshTimeline = 1 << 2,
        All = SyncEditorSelection | RestoreSelectedCameraState | RefreshTimeline
    }

    private readonly FlybyTimelineLevel _level;
    private readonly FlybyPreviewController _preview;
    private readonly ICameraRequests _camera;
    private readonly INotificationService _notifications;
    private readonly ViewMessages _messages;
    private readonly Dispatcher _dispatcher;
    private readonly IMessageService _messageService;
    private readonly ILocalizationService _localizationService;

    private bool _isUpdating;
    private bool _isApplyingProperty;
    private bool _isSyncingSelection;
    private bool _suppressNextAddedCameraZoomToFit;
    private bool _isDisposed;
    private bool _isTimelineRefreshQueued;
    private bool _queuedTimelineRefreshCameraList;
    private bool _queuedTimelineRefreshTimeline;
    private bool _queuedTimelineRefreshPreview;
    private int _activeDraggedCameraIndex = -1;
    private FlybyCameraInstance[]? _cachedVisibleCameras;
    private FlybySequenceTiming? _cachedSequenceTiming;
    private FlybyCameraInstance[]? _cachedSequenceTimingCameras;
    private DispatcherOperation? _queuedTimelineRefreshOperation;

    /// <summary>
    /// Gets the available flyby sequence ids shown in the UI.
    /// </summary>
    public ObservableCollection<ushort> AvailableSequences { get; } = [];

    /// <summary>
    /// Gets the camera items for the currently selected sequence.
    /// </summary>
    public ObservableCollection<FlybyCameraItemViewModel> CameraList { get; } = [];

    /// <summary>
    /// Stores the currently selected flyby sequence id.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSequenceSelected))]
    private ushort? _selectedSequence;

    /// <summary>
    /// Stores the currently selected camera item.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditProperties))]
    private FlybyCameraItemViewModel? _selectedCamera;

    /// <summary>
    /// Stores whether sequence playback is currently active.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlayStopIcon))]
    [NotifyPropertyChangedFor(nameof(PlayStopTooltip))]
    private bool _isPlaying;

    /// <summary>
    /// Gets whether the editor is currently showing a flyby preview.
    /// </summary>
    public bool IsPreviewActive => _preview.IsPreviewActive;

    /// <summary>
    /// Gets whether a flyby slows down before a pause and speeds up behind it.
    /// </summary>
    private bool UseSmoothPause => FlybyConstants.UseSmoothPause(_level.Level);

    // Camera properties for the selected camera.
    /// <summary>
    /// Stores the editable speed value of the selected camera.
    /// </summary>
    [ObservableProperty]
    private float _cameraSpeed;

    /// <summary>
    /// Stores the editable field-of-view value of the selected camera.
    /// </summary>
    [ObservableProperty]
    private float _cameraFov;

    /// <summary>
    /// Stores the editable roll value of the selected camera.
    /// </summary>
    [ObservableProperty]
    private float _cameraRoll;

    /// <summary>
    /// Stores the editable X rotation value of the selected camera.
    /// </summary>
    [ObservableProperty]
    private float _cameraRotationX;

    /// <summary>
    /// Stores the editable Y rotation value of the selected camera.
    /// </summary>
    [ObservableProperty]
    private float _cameraRotationY;

    /// <summary>
    /// Stores the editable timer value of the selected camera.
    /// </summary>
    [ObservableProperty]
    private short _cameraTimer;

    /// <summary>
    /// Stores the editable flags value of the selected camera.
    /// </summary>
    [ObservableProperty]
    private ushort _cameraFlags;

    /// <summary>
    /// Stores the formatted real playback time shown at the playhead in the UI.
    /// </summary>
    [ObservableProperty]
    private string _playheadTimecode = "00:00.00";

    /// <summary>
    /// Stores the current playhead position in timeline seconds. Negative values indicate the playhead is hidden.
    /// </summary>
    [ObservableProperty]
    private float _playheadSeconds = -1.0f;

    /// <summary>
    /// Gets the icon resource used for the play or stop button.
    /// </summary>
    private static readonly System.Windows.Media.ImageSource StopIconSource = TombLib.Icons.IconSources.LoadLive("Actions/Transport/Stop");
    private static readonly System.Windows.Media.ImageSource PlayIconSource = TombLib.Icons.IconSources.LoadLive("Actions/play");

    public System.Windows.Media.ImageSource PlayStopIcon => IsPlaying ? StopIconSource : PlayIconSource;

    /// <summary>
    /// Gets the tooltip text used for the play or stop button.
    /// </summary>
    public string PlayStopTooltip => IsPlaying
        ? _localizationService["StopSequenceTooltip"]
        : _localizationService["PlaySequenceTooltip"];

    /// <summary>
    /// Gets whether a flyby sequence is currently selected.
    /// </summary>
    public bool HasSequenceSelected => SelectedSequence.HasValue;

    /// <summary>
    /// Gets whether the selected camera properties can currently be edited.
    /// </summary>
    public bool CanEditProperties => SelectedCamera is not null && !IsPlaying;

    // Selected cameras are tracked by instance so refreshes do not invalidate selection state.
    private readonly HashSet<FlybyCameraInstance> _selectedCameras = [];

    /// <summary>
    /// Gets the currently selected flyby cameras.
    /// </summary>
    public IReadOnlyCollection<FlybyCameraInstance> SelectedCameras => _selectedCameras;

    // Temporary sequences added by user (persist until window closes).
    private readonly HashSet<ushort> _userAddedSequences = [];

    /// <summary>
    /// Fired when the timeline needs a visual refresh.
    /// </summary>
    public event Action? TimelineRefreshRequested;

    /// <summary>
    /// Fired when the timeline should zoom to fit the current sequence.
    /// </summary>
    public event Action? ZoomToFitRequested;

    /// <summary>
    /// Creates the main view model for the flyby timeline UI.
    /// </summary>
    /// <param name="level">What the timeline does with the open level.</param>
    /// <param name="preview">Plays the sequence in the 3D view. The timeline ends it.</param>
    /// <param name="camera">The requests to the camera of the 3D view.</param>
    /// <param name="notifications">Shows the messages to the user.</param>
    /// <param name="messages">The messages that the timeline follows.</param>
    /// <param name="messageService">Asks the user.</param>
    /// <param name="localizationService">The texts.</param>
    /// <param name="dispatcher">Dispatcher used to delay refresh requests onto the UI thread.</param>
    public FlybyTimelineViewModel(
        FlybyTimelineLevel level,
        FlybyPreviewController preview,
        ICameraRequests camera,
        INotificationService notifications,
        ViewMessages messages,
        IMessageService messageService,
        ILocalizationService localizationService,
        Dispatcher dispatcher)
    {
        _level = level;
        _preview = preview;
        _camera = camera;
        _notifications = notifications;
        _messages = messages;
        _messageService = messageService;
        _localizationService = localizationService.WithKeysFor(this);
        _dispatcher = dispatcher;

        _preview.StateChanged += OnPreviewStateChanged;
        _preview.PlayheadChanged += OnPreviewPlayheadChanged;

        messages.For(this)
            .On<LevelOpenedMessage>(static (timeline, _) => timeline.HandleLevelOpened())
            .On<GameVersionChangedMessage>(static (timeline, _) => timeline.HandleGameVersionChanged())
            .On<RoomPositionChangedMessage>(static (timeline, message) => timeline.HandleRoomPositionChanged(message.Room))
            .On<ObjectChangedMessage>(static (timeline, message) => timeline.HandleObjectChanged(message))
            .On<CameraPreviewToggledMessage>(static (timeline, message) => timeline.HandlePreviewToggled(message))
            .On<ObjectSelectionChangedMessage>(static (timeline, message) => timeline.HandleObjectSelectionChanged(message.Current));

        RefreshSequenceList();
    }

    /// <summary>
    /// Stops listening to the preview and to the messages.
    /// </summary>
    public void Cleanup()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;
        AbortQueuedTimelineRefresh();

        _preview.StateChanged -= OnPreviewStateChanged;
        _preview.PlayheadChanged -= OnPreviewPlayheadChanged;
        _preview.Dispose();

        _messages.Stop(this);
    }

    /// <summary>
    /// Gets the best available owner window for flyby modal dialogs.
    /// </summary>
    public IWindowOwner? DialogOwner => WPFUtils.GetWindowOwner();
}
