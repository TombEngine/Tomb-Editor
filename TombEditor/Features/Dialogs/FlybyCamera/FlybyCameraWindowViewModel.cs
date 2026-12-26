#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using TombEditor.Features.FlybyTimeline.Sequence;
using TombEditor.FlybyCameras;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Viewport;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.FlybyCamera;

public sealed record DofModeItem(DofMode Mode, string DisplayName);

internal partial class FlybyCameraWindowViewModel : DialogViewModel
{
    private const int FlagBitCount = 16;

    private readonly Level _level;
    private readonly IViewportService _viewport;
    private readonly ICameraRequests _camera;
    private readonly ISelectionService _selection;
    private readonly ILocalizationService _localizationService;

    // Keeps the edits of every visited camera out of the level until OK.
    private readonly FlybyCameraEditSession _session;

    private bool _loading = true;
    private bool _ownedPreview;
    private bool _restoreOriginalValues;

    [ObservableProperty] private decimal _sequence;
    [ObservableProperty] private decimal _number;
    [ObservableProperty] private decimal _timer;
    [ObservableProperty] private decimal _speed;
    [ObservableProperty] private decimal _fov;
    [ObservableProperty] private decimal _roll;
    [ObservableProperty] private decimal _rotationX;
    [ObservableProperty] private decimal _rotationY;
    [ObservableProperty] private decimal _dofDistance;
    [ObservableProperty] private decimal _dofRange;
    [ObservableProperty] private decimal _dofStrength;
    [ObservableProperty] private DofModeItem _selectedDofMode;

    public ObservableCollection<FlybyFlagBitViewModel> Flags { get; } = new();
    public IReadOnlyList<DofModeItem> DofModes { get; }

    /// <summary>Whether the engine has the depth of field of a flyby camera.</summary>
    public bool HasDepthOfField { get; }

    /// <summary>The cameras that Previous and Next step through: the sequence of the first camera as it was when the dialog opened.</summary>
    public IReadOnlyList<FlybyCameraInstance> Cameras => _session.Cameras;

    /// <summary>The cameras that the dialog changed, once it was accepted.</summary>
    public IReadOnlyList<FlybyCameraInstance> ChangedCameras { get; private set; } = [];

    /// <summary>Upper bound for the FOV editor; a full 180 degrees would make the projection degenerate.</summary>
    public decimal MaxFov => (decimal)FlybyFieldOfView.MaxDegrees;

    /// <summary>The highest sequence that can be chosen: that of the engine, or a higher one that the camera has already.</summary>
    public decimal MaxSequence { get; }

    /// <summary>Whether the flags are shown; an engine without flyby sequences ignores them, and the window is compact.</summary>
    public bool ShowFlags { get; }

    public double WindowWidth => ShowFlags ? 561.0 : 250.0;

    public FlybyCameraWindowViewModel(
        FlybyCameraInstance flyByCamera,
        LevelSession session,
        IViewportService viewport,
        ICameraRequests camera,
        ISelectionService selection,
        ILocalizationService? localizationService = null)
    {
        _level = session.Level;
        _viewport = viewport;
        _camera = camera;
        _selection = selection;
        _session = new FlybyCameraEditSession(_level, flyByCamera);
        _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        CameraRules rules = _level.Settings.Engine.Cameras;

        HasDepthOfField = rules.HasDepthOfField;
        MaxSequence = Math.Max(rules.MaxFlybySequence, flyByCamera.Sequence);
        ShowFlags = rules.HasFlybys(_level.Settings);

        DofModes = new List<DofModeItem>
        {
            new(DofMode.None, _localizationService["DofModeNone"]),
            new(DofMode.Full, _localizationService["DofModeFull"]),
            new(DofMode.Front, _localizationService["DofModeFront"]),
            new(DofMode.Back, _localizationService["DofModeBack"])
        };

        _selectedDofMode = DofModes[0];

        BuildFlagBits();
        LoadCurrentCamera();
    }

    // Shows the edited values of the current camera, which is not an edit of it.
    private void LoadCurrentCamera()
    {
        _loading = true;

        FlybyCameraValues values = _session.CurrentValues;

        Sequence = values.Sequence;
        Number = values.Number;
        Timer = values.Timer;
        Speed = (decimal)values.Speed;
        Fov = (decimal)values.Fov;
        Roll = (decimal)values.Roll;
        RotationX = (decimal)values.RotationX;
        RotationY = (decimal)values.RotationY;
        DofDistance = (decimal)values.DofDistance;
        DofRange = (decimal)values.DofRange;
        DofStrength = (decimal)values.DofStrength;
        SelectedDofMode = FindDofMode(values.DofMode);

        foreach (FlybyFlagBitViewModel bit in Flags)
            bit.IsChecked = FlybySequenceHelper.GetFlagBit(values.Flags, bit.Index);

        _loading = false;
    }

    private DofModeItem FindDofMode(DofMode mode)
    {
        foreach (DofModeItem item in DofModes)
            if (item.Mode == mode)
                return item;
        return DofModes[0];
    }

    private void BuildFlagBits()
    {
        for (int i = 0; i < FlagBitCount; i++)
            Flags.Add(new FlybyFlagBitViewModel(i, GetBitLabel(i), isChecked: false));
    }

    private string GetBitLabel(int index)
    {
        CameraRules cameras = _level.Settings.Engine.Cameras;

        return index switch
        {
            1 when cameras.HasFlybyVignette => _localizationService[cameras.DrawsFlybyVignette ? "Bit1TR5" : "Bit1TEN"],
            4 when cameras.CanHideLaraInFlybys => _localizationService["Bit4TR5"],
            12 when cameras.HasFlybyFadeIn => _localizationService["Bit12TR5"],
            13 when cameras.HasFlybyFadeOut => _localizationService["Bit13TR5"],
            15 when cameras.FlybyStopCamera == FlybyStopCamera.First => _localizationService["Bit15First"],
            15 when cameras.FlybyStopCamera == FlybyStopCamera.Last => _localizationService["Bit15Last"],
            15 when cameras.FlybyStopCamera == FlybyStopCamera.AtSequenceNumber => _localizationService["Bit15TR4"],
            _ => _localizationService[$"Bit{index}"]
        };
    }

    // Live-preview hooks for the parameters the editor renders in real time.

    partial void OnFovChanged(decimal value) => PreviewParameterChanged();
    partial void OnRollChanged(decimal value) => PreviewParameterChanged();
    partial void OnRotationXChanged(decimal value) => PreviewParameterChanged();
    partial void OnRotationYChanged(decimal value) => PreviewParameterChanged();
    partial void OnDofDistanceChanged(decimal value) => PreviewParameterChanged();
    partial void OnDofRangeChanged(decimal value) => PreviewParameterChanged();
    partial void OnDofStrengthChanged(decimal value) => PreviewParameterChanged();
    partial void OnSelectedDofModeChanged(DofModeItem value) => PreviewParameterChanged();

    private void PreviewParameterChanged()
    {
        if (_loading)
            return;

        KeepPendingValues();
        _session.ShowEditedView();
        _camera.ShowPreviewFrame(_session.Current);
    }

    /// <summary>
    /// Engages the camera preview if it is not already running for some other reason
    /// (flyby timeline, fly-mode).
    /// </summary>
    public void BeginPreview()
    {
        if (_viewport.FlyMode)
            return;

        if (_viewport.CameraPreview == CameraPreviewType.None)
        {
            _camera.ToggleCameraPreview(true);
            _ownedPreview = true;
        }

        _camera.ShowPreviewFrame(_session.Current);
    }

    /// <summary>
    /// Drops preview ownership and (if requested) gives every camera the values it had when the dialog opened.
    /// </summary>
    public void EndPreview()
    {
        if (_restoreOriginalValues)
        {
            _session.Restore();

            if (!_ownedPreview && _viewport.CameraPreview != CameraPreviewType.None)
                _camera.ShowPreviewFrame(_session.Current);
        }

        if (_ownedPreview && _viewport.CameraPreview != CameraPreviewType.None)
            _camera.ToggleCameraPreview(false);
    }

    /// <summary>
    /// Invoked by the view when the window is being closed without an explicit OK/Cancel.
    /// Pending changes are accepted when the user closes via the window chrome.
    /// </summary>
    public override bool CanClose()
    {
        if (_restoreOriginalValues || DialogResult is true)
            return true;

        AcceptPendingChanges();
        RecordResult(true);

        return true;
    }

    private void AcceptPendingChanges()
    {
        KeepPendingValues();
        _session.Accept();
        ChangedCameras = _session.ChangedCameras;
    }

    private void KeepPendingValues()
        => _session.Edit(new FlybyCameraValues
        {
            Sequence = (ushort)Sequence,
            Number = (ushort)Number,
            Timer = (short)Timer,
            Flags = CollectFlags(),
            Speed = (float)Speed,
            Fov = (float)Fov,
            Roll = (float)Roll,
            RotationX = (float)RotationX,
            RotationY = (float)RotationY,
            DofMode = SelectedDofMode.Mode,
            DofDistance = (float)DofDistance,
            DofRange = (float)DofRange,
            DofStrength = (float)DofStrength
        });

    private ushort CollectFlags()
    {
        ushort flags = 0;

        foreach (FlybyFlagBitViewModel bit in Flags)
            flags = FlybySequenceHelper.SetFlagBit(flags, bit.Index, bit.IsChecked);

        return flags;
    }

    private bool HasPrevious => _session.HasPrevious;

    private bool HasNext => _session.HasNext;

    /// <summary>Keeps the edits of the current camera and goes to the one before it in the sequence.</summary>
    [RelayCommand(CanExecute = nameof(HasPrevious))]
    private void Previous()
    {
        KeepPendingValues();
        _session.MovePrevious();
        ShowCurrentCamera();
    }

    /// <summary>Keeps the edits of the current camera and goes to the one after it in the sequence.</summary>
    [RelayCommand(CanExecute = nameof(HasNext))]
    private void Next()
    {
        KeepPendingValues();
        _session.MoveNext();
        ShowCurrentCamera();
    }

    private void ShowCurrentCamera()
    {
        LoadCurrentCamera();
        PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();

        // The flyby timeline follows the selection and reads the level, so the edited view comes after it. The timeline may also preview its own playhead.
        _selection.SelectObject(_session.Current);
        _session.ShowEditedView();

        if (!_viewport.FlyMode && _viewport.CameraPreview != CameraPreviewType.None)
            _camera.ShowPreviewFrame(_session.Current);
    }

    [RelayCommand]
    private void Confirm()
    {
        AcceptPendingChanges();
        RequestClose(true);
    }

    [RelayCommand]
    private void Cancel()
    {
        _restoreOriginalValues = true;
        RequestClose(false);
    }
}
