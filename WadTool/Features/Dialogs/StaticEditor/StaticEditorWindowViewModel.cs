#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.MessageBox;
using NLog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using WadTool.Controls;
using WadTool.Editors;
using WadTool.Notifications;
using WadTool.Operations;
using WadTool.Services;
using WadTool.Sessions;

namespace WadTool.Features.Dialogs.StaticEditor;

/// <summary>
/// Edits a clone of a <see cref="WadStatic"/>
/// (visibility / collision boxes, transform, lights, shatter attributes) using the WPF
/// <see cref="PanelRenderingStaticEditor"/> 3D view, committing back to the wad on OK.
/// </summary>
public partial class StaticEditorWindowViewModel : DialogViewModel
{
    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

    private readonly EditorSession _session;
    private readonly Configuration _configuration;
    private readonly IReferenceLevelService _referenceLevel;
    private readonly IEditorLauncher _editors;
    // Resolved only when the 3D panel attaches, so building the view model needs no Direct3D device.
    private readonly Wad2 _wad;
    private readonly WadStatic _opened;
    private readonly WadStatic _static;
    private readonly EditorStateHistory<StaticState> _history;

    private PanelRenderingStaticEditor? _panel;
    private bool _initializing = true;
    private bool _suppressLightSelectionSync;

    // What the user can change, as it was when the editor opened.
    private StaticState? _openedState;

    // The state that was taken last, whose copies of the vertex data the next one shares when nothing changed there.
    private StaticState? _lastState;

    // Transform
    [ObservableProperty] private bool _keepProportions = true;
    [ObservableProperty] private double _positionX;
    [ObservableProperty] private double _positionY;
    [ObservableProperty] private double _positionZ;

    // Visibility box
    [ObservableProperty] private double _visBoxMinX, _visBoxMinY, _visBoxMinZ, _visBoxMaxX, _visBoxMaxY, _visBoxMaxZ;
    [ObservableProperty] private bool _isVisibilityBoxUpsideDown;

    // Collision box
    [ObservableProperty] private double _colBoxMinX, _colBoxMinY, _colBoxMinZ, _colBoxMaxX, _colBoxMaxY, _colBoxMaxZ;
    [ObservableProperty] private bool _isCollisionBoxUpsideDown;

    // Whether the user typed into the fields of a box: only then are its values put in order when the editor is accepted.
    private bool _visibilityBoxEdited, _collisionBoxEdited;

    // Lighting
    [ObservableProperty] private double _ambient;
    [ObservableProperty] private double _intensity;
    [ObservableProperty] private double _radius;
    [ObservableProperty] private bool _intensityEnabled;
    [ObservableProperty] private bool _radiusEnabled;
    [ObservableProperty] private bool _ambientEnabled = true;
    [ObservableProperty] private bool _lightsEnabled = true;
    [ObservableProperty] private bool _addLightEnabled = true;
    [ObservableProperty] private bool _deleteLightEnabled = true;
    [ObservableProperty] private int _lightingTypeIndex;
    [ObservableProperty] private StaticLightItem? _selectedLight;

    // Shatter
    [ObservableProperty] private bool _shatter;
    [ObservableProperty] private bool _shatterControlsEnabled;
    [ObservableProperty] private bool _soundEnabled;
    [ObservableProperty] private bool _playEnabled;
    [ObservableProperty] private int _soundIdIndex = -1;

    // Draw options
    [ObservableProperty] private bool _drawGrid = true;
    [ObservableProperty] private bool _drawGizmo = true;
    [ObservableProperty] private bool _arrowsFollowObject;
    [ObservableProperty] private bool _drawLights = true;
    [ObservableProperty] private bool _drawNormals;
    [ObservableProperty] private bool _drawVisibilityBox;
    [ObservableProperty] private bool _drawCollisionBox;

    public ObservableCollection<StaticLightItem> Lights { get; } = new();
    public ObservableCollection<string> SoundIds { get; } = new();

    /// <summary>Gets the notifications of the editor, which its window shows as a popup over the 3D view.</summary>
    public NotificationService Notifications { get; } = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="StaticEditorWindowViewModel"/> class over an editor session whose target is the static of a wad. The mesh file prompts read the
    /// wad of the target, and the launcher opens the mesh editor on the mesh of the static.
    /// </summary>
    public StaticEditorWindowViewModel(EditorSession session, Configuration configuration, IReferenceLevelService referenceLevel, IEditorLauncher editors, WadStatic staticMesh)
    {
        _session = session;
        _configuration = configuration;
        _referenceLevel = referenceLevel;
        _editors = editors;
        _wad = session.Target.Wad;
        _arrowsFollowObject = configuration.Gizmo_ArrowsFollowObject;
        _opened = staticMesh;
        _static = staticMesh.Clone();

        // Clone shares the list of the lights, and its lights, with the object of the wad. The editor changes them in place, so the working copy gets lights of its own: Cancel then leaves
        // the object as it was, and Save puts the edited ones in.
        _static.Lights = [.. staticMesh.Lights.Select(static light => new WadLight(light.Position, light.Radius, light.Intensity))];

        _history = new EditorStateHistory<StaticState>(WadToolUndoManager.Of(session), GetState, RestoreState);

        Title = "Static editor";

        SoundIds.Add("Default");
        foreach (var entry in WadSounds.GetFormattedList(_referenceLevel.Level, _wad.GameVersion))
            SoundIds.Add(entry);
    }

    /// <summary>Gets the undo and the redo of the editor.</summary>
    public EditorHistory History => _history;

    /// <summary>Called by the window once the rendering panel is hosted.</summary>
    public void AttachPanel(PanelRenderingStaticEditor panel)
    {
        _panel = panel;

        panel.InitializeRendering(_configuration, _wad.GameVersion);
        panel.Static = _static;
        panel.DrawGrid = true;
        panel.DrawGizmo = true;
        panel.DrawLights = true;

        LoadFields();

        panel.SelectedLightChanged += OnSelectedLightChanged;
        panel.LightsChanged += OnLightsChanged;
        panel.LightListChanged += OnLightListChanged;
        panel.GizmoMoved += OnGizmoMoved;
        panel.MouseDown += OnPanelMouseDown;
    }

    // The part of attaching the panel that needs no viewport: the fields show the working copy, and from now on they change it.
    internal void LoadFields()
    {
        ShowState();
        _initializing = false;
        _openedState = GetState();
        _history.Start();
    }

    private StaticState GetState()
        => _lastState = new StaticState
        {
            VisibilityBox = (_static.VisibilityBox, _visibilityBoxEdited),
            CollisionBox = (_static.CollisionBox, _collisionBoxEdited),
            AmbientLight = _static.AmbientLight,
            Shatter = _static.Shatter,
            ShatterSoundId = _static.ShatterSoundID,
            Mesh = _static.Mesh,
            ScaleNote = _static.ScaleNote,
            LightingType = _static.Mesh.LightingType,
            Transform = _panel is null ? (Vector3.Zero, Vector3.Zero, Vector3.One) : (_panel.StaticPosition, _panel.StaticRotation, _panel.StaticScale),
            Lights = [.. _static.Lights.Select(static light => (light, light.Position, light.Radius, light.Intensity))],
            Normals = StaticState.Copy(_static.Mesh.VertexNormals, _lastState?.Normals),
            Colors = StaticState.Copy(_static.Mesh.VertexColors, _lastState?.Colors),
            SelectedLight = _panel?.SelectedLight
        };

    private void RestoreState(StaticState state)
    {
        (_static.VisibilityBox, _visibilityBoxEdited) = state.VisibilityBox;
        (_static.CollisionBox, _collisionBoxEdited) = state.CollisionBox;
        _static.AmbientLight = state.AmbientLight;
        _static.Shatter = state.Shatter;
        _static.ShatterSoundID = state.ShatterSoundId;

        _static.Mesh = state.Mesh;
        _static.ScaleNote = state.ScaleNote;
        _static.Mesh.LightingType = state.LightingType;
        _static.Mesh.VertexNormals = [.. state.Normals];
        _static.Mesh.VertexColors = [.. state.Colors];
        _static.Version = DataVersion.GetNext();

        _static.Lights.Clear();

        foreach (var (light, position, radius, intensity) in state.Lights)
        {
            light.Position = position;
            light.Radius = radius;
            light.Intensity = intensity;
            _static.Lights.Add(light);
        }

        if (_panel is not null)
        {
            (_panel.StaticPosition, _panel.StaticRotation, _panel.StaticScale) = state.Transform;
            _panel.SelectedLight = state.SelectedLight;

            if (state.LightingType == WadMeshLightingType.Normals)
                _panel.Action = PanelRenderingStaticEditor.StaticEditorAction.Normal;

            _panel.UpdateMesh();
        }

        ShowState();
    }

    private void ShowState()
    {
        bool previous = _initializing;
        _initializing = true;
        SyncVisibilityBoxFromModel();
        SyncCollisionBoxFromModel();
        SyncPositionFromPanel();
        RefreshLightsList();
        UpdateLightUI();
        UpdateShatterUI();
        Ambient = _static.AmbientLight;
        _initializing = previous;
    }

    public void Detach()
    {
        if (_panel is null)
            return;

        _panel.SelectedLightChanged -= OnSelectedLightChanged;
        _panel.LightsChanged -= OnLightsChanged;
        _panel.LightListChanged -= OnLightListChanged;
        _panel.GizmoMoved -= OnGizmoMoved;
        _panel.MouseDown -= OnPanelMouseDown;
    }

    /// <summary>Called when the 3D view moved the static (gizmo drag); refreshes the position fields.</summary>
    public void RefreshPositionFromPanel() => SyncPositionFromPanel();

    private void OnSelectedLightChanged(object? sender, EventArgs e)
    {
        UpdateLightUI();
        _history.NoteSelection();
    }

    private void OnLightListChanged()
        => _history.Commit();

    // A drag of a gizmo is one step, which the next press of a button ends.
    private void OnGizmoMoved()
        => _history.Commit(nameof(PanelRenderingStaticEditor.GizmoMoved));

    private void OnPanelMouseDown(object? sender, PointerEventArgs e)
        => _history.EndEdit();

    private void OnLightsChanged(object? sender, EventArgs e)
    {
        RefreshLightsList();
        UpdateLightUI();
        _static.Version = DataVersion.GetNext();
        _panel?.Invalidate();
    }

    // ---- Transform ----

    partial void OnPositionXChanged(double value) => SetPanelPosition(nameof(PositionX));
    partial void OnPositionYChanged(double value) => SetPanelPosition(nameof(PositionY));
    partial void OnPositionZChanged(double value) => SetPanelPosition(nameof(PositionZ));

    private void SetPanelPosition(string field)
    {
        if (_initializing || _panel is null)
            return;

        _panel.StaticPosition = new Vector3((float)PositionX, (float)PositionY, (float)PositionZ);
        _panel.Invalidate();
        _history.Commit(field);
    }

    private void SyncPositionFromPanel()
    {
        if (_panel is null)
            return;

        bool previous = _initializing;
        _initializing = true;
        PositionX = _panel.StaticPosition.X;
        PositionY = _panel.StaticPosition.Y;
        PositionZ = _panel.StaticPosition.Z;
        _initializing = previous;
    }

    // ---- Visibility box ----

    partial void OnVisBoxMinXChanged(double value) => ApplyVisibilityBox(false, 'X', value);
    partial void OnVisBoxMinYChanged(double value) => ApplyVisibilityBox(false, 'Y', value);
    partial void OnVisBoxMinZChanged(double value) => ApplyVisibilityBox(false, 'Z', value);
    partial void OnVisBoxMaxXChanged(double value) => ApplyVisibilityBox(true, 'X', value);
    partial void OnVisBoxMaxYChanged(double value) => ApplyVisibilityBox(true, 'Y', value);
    partial void OnVisBoxMaxZChanged(double value) => ApplyVisibilityBox(true, 'Z', value);

    private void ApplyVisibilityBox(bool isMax, char axis, double value)
    {
        if (_initializing)
            return;

        _static.VisibilityBox = WithBoxComponent(_visibilityBoxEdited ? _static.VisibilityBox : StaticBox.InGameOrder(_static.VisibilityBox), isMax, axis, value);
        _visibilityBoxEdited = true;
        IsVisibilityBoxUpsideDown = false;
        _panel?.Invalidate();
        _history.Commit((nameof(WadStatic.VisibilityBox), isMax, axis));
    }

    private void SetVisibilityBox(BoundingBox box)
    {
        _static.VisibilityBox = box;
        _visibilityBoxEdited = false;
        SyncVisibilityBoxFromModel();
        _panel?.Invalidate();
    }

    private void SyncVisibilityBoxFromModel()
    {
        bool previous = _initializing;
        _initializing = true;
        IsVisibilityBoxUpsideDown = !_visibilityBoxEdited && StaticBox.IsUpsideDown(_static.VisibilityBox);
        var box = StaticBox.SwapHeights(_visibilityBoxEdited ? _static.VisibilityBox : StaticBox.InGameOrder(_static.VisibilityBox));
        VisBoxMinX = box.Minimum.X;
        VisBoxMinY = box.Minimum.Y;
        VisBoxMinZ = box.Minimum.Z;
        VisBoxMaxX = box.Maximum.X;
        VisBoxMaxY = box.Maximum.Y;
        VisBoxMaxZ = box.Maximum.Z;
        _initializing = previous;
    }

    // ---- Collision box ----

    partial void OnColBoxMinXChanged(double value) => ApplyCollisionBox(false, 'X', value);
    partial void OnColBoxMinYChanged(double value) => ApplyCollisionBox(false, 'Y', value);
    partial void OnColBoxMinZChanged(double value) => ApplyCollisionBox(false, 'Z', value);
    partial void OnColBoxMaxXChanged(double value) => ApplyCollisionBox(true, 'X', value);
    partial void OnColBoxMaxYChanged(double value) => ApplyCollisionBox(true, 'Y', value);
    partial void OnColBoxMaxZChanged(double value) => ApplyCollisionBox(true, 'Z', value);

    private void ApplyCollisionBox(bool isMax, char axis, double value)
    {
        if (_initializing)
            return;

        _static.CollisionBox = WithBoxComponent(_collisionBoxEdited ? _static.CollisionBox : StaticBox.InGameOrder(_static.CollisionBox), isMax, axis, value);
        _collisionBoxEdited = true;
        IsCollisionBoxUpsideDown = false;
        _panel?.Invalidate();
        _history.Commit((nameof(WadStatic.CollisionBox), isMax, axis));
    }

    private void SetCollisionBox(BoundingBox box)
    {
        _static.CollisionBox = box;
        _collisionBoxEdited = false;
        SyncCollisionBoxFromModel();
        _panel?.Invalidate();
    }

    // The box around the mesh as the 3D view shows it, moved, turned and scaled.
    private BoundingBox BoxAroundMesh()
        => _static.Mesh.CalculateBoundingBox(_panel?.GizmoTransform ?? Matrix4x4.Identity);

    // Writes one field into a stored box. Only the edited component is written, so a box beyond the UI range is not clamped by editing another field. A minimum above the maximum stays as
    // it is typed: the user may be about to type the other field.
    private static BoundingBox WithBoxComponent(BoundingBox stored, bool isMax, char axis, double value)
    {
        var box = StaticBox.SwapHeights(stored);
        var corner = isMax ? box.Maximum : box.Minimum;

        switch (axis)
        {
            case 'X':
                corner.X = (float)value;
                break;

            case 'Y':
                corner.Y = (float)value;
                break;

            default:
                corner.Z = (float)value;
                break;
        }

        return StaticBox.SwapHeights(isMax ? new BoundingBox(box.Minimum, corner) : new BoundingBox(corner, box.Maximum));
    }

    private void SyncCollisionBoxFromModel()
    {
        bool previous = _initializing;
        _initializing = true;
        IsCollisionBoxUpsideDown = !_collisionBoxEdited && StaticBox.IsUpsideDown(_static.CollisionBox);
        var box = StaticBox.SwapHeights(_collisionBoxEdited ? _static.CollisionBox : StaticBox.InGameOrder(_static.CollisionBox));
        ColBoxMinX = box.Minimum.X;
        ColBoxMinY = box.Minimum.Y;
        ColBoxMinZ = box.Minimum.Z;
        ColBoxMaxX = box.Maximum.X;
        ColBoxMaxY = box.Maximum.Y;
        ColBoxMaxZ = box.Maximum.Z;
        _initializing = previous;
    }

    // ---- Lighting ----

    partial void OnAmbientChanged(double value)
    {
        if (_initializing || _panel is null)
            return;

        _static.AmbientLight = (short)value;
        _panel.UpdateLights();
        _history.Commit(nameof(Ambient));
    }

    partial void OnIntensityChanged(double value)
    {
        if (_initializing || _panel?.SelectedLight is null)
            return;

        _panel.SelectedLight.Intensity = (float)value;
        _panel.UpdateLights();
        _history.Commit((nameof(Intensity), _panel.SelectedLight));
    }

    partial void OnRadiusChanged(double value)
    {
        if (_initializing || _panel?.SelectedLight is null)
            return;

        _panel.SelectedLight.Radius = (float)value;
        _panel.UpdateLights();
        _history.Commit((nameof(Radius), _panel.SelectedLight));
    }

    partial void OnSelectedLightChanged(StaticLightItem? value)
    {
        if (_suppressLightSelectionSync || _panel is null)
            return;

        _panel.SelectedLight = value?.Light;
        _panel.Invalidate();
        _history.NoteSelection();
    }

    partial void OnLightingTypeIndexChanged(int value)
    {
        if (_initializing || _panel is null)
            return;

        if (value == (int)WadMeshLightingType.Normals)
        {
            _static.Mesh.LightingType = WadMeshLightingType.Normals;
            _panel.Action = PanelRenderingStaticEditor.StaticEditorAction.Normal;
            _panel.SelectedLight = null;
            _static.Lights.Clear();
            RefreshLightsList();
        }
        else
        {
            _static.Mesh.LightingType = WadMeshLightingType.VertexColors;
        }

        UpdateLightUI();
        _panel.Invalidate();
        _history.Commit();
    }

    private void RefreshLightsList()
    {
        var selectedLight = _panel?.SelectedLight;

        // Rebuilding the list clears its selection, which must not reset the panel selection.
        _suppressLightSelectionSync = true;

        try
        {
            Lights.Clear();

            foreach (var light in _static.Lights)
                Lights.Add(new StaticLightItem(light, "Light #" + _static.Lights.IndexOf(light)));

            SelectedLight = Lights.FirstOrDefault(item => ReferenceEquals(item.Light, selectedLight));
        }
        finally
        {
            _suppressLightSelectionSync = false;
        }
    }

    private void UpdateLightUI()
    {
        bool previous = _initializing;
        _initializing = true;

        if (_panel?.SelectedLight is not null)
        {
            IntensityEnabled = true;
            Intensity = _panel.SelectedLight.Intensity;
            RadiusEnabled = true;
            Radius = _panel.SelectedLight.Radius;
        }
        else
        {
            IntensityEnabled = false;
            RadiusEnabled = false;
        }

        // Keep the list selection in step with the panel selection without re-entering the setter.
        _suppressLightSelectionSync = true;
        SelectedLight = Lights.FirstOrDefault(item => ReferenceEquals(item.Light, _panel?.SelectedLight));
        _suppressLightSelectionSync = false;

        LightingTypeIndex = (int)_static.Mesh.LightingType;

        // A mesh that is lit by its normals has no lights.
        bool hasLights = _static.Mesh.LightingType != WadMeshLightingType.Normals;
        AddLightEnabled = DeleteLightEnabled = AmbientEnabled = LightsEnabled = hasLights;
        IntensityEnabled &= hasLights;
        RadiusEnabled &= hasLights;

        _initializing = previous;
    }

    // ---- Shatter ----

    partial void OnShatterChanged(bool value)
    {
        if (_initializing)
            return;

        _static.Shatter = value;
        UpdateShatterUI();
        _history.Commit();
    }

    partial void OnSoundIdIndexChanged(int value)
    {
        if (_initializing || value == -1)
            return;

        _static.ShatterSoundID = value - 1;
        _history.Commit();
    }

    private void UpdateShatterUI()
    {
        bool previous = _initializing;
        _initializing = true;

        if (!EngineSpec.OfOrUnknown(_wad.GameVersion).Wads.HasShatterOnStatics)
        {
            ShatterControlsEnabled = false;
            SoundEnabled = false;
            PlayEnabled = false;
        }
        else
        {
            ShatterControlsEnabled = true;
            SoundEnabled = _static.Shatter;
            PlayEnabled = _referenceLevel.Level is not null && _static.Shatter;
        }

        Shatter = _static.Shatter;
        SoundIdIndex = SoundIds.Count - 1 > _static.ShatterSoundID ? _static.ShatterSoundID + 1 : -1;

        _initializing = previous;
    }

    // ---- Draw options ----

    partial void OnKeepProportionsChanged(bool value) => SetDrawFlag(() => _panel!.KeepProportions = value);
    partial void OnDrawGridChanged(bool value) => SetDrawFlag(() => _panel!.DrawGrid = value);
    partial void OnDrawGizmoChanged(bool value) => SetDrawFlag(() => _panel!.DrawGizmo = value);
    partial void OnArrowsFollowObjectChanged(bool value) => SetDrawFlag(() => _configuration.Gizmo_ArrowsFollowObject = value);
    partial void OnDrawLightsChanged(bool value) => SetDrawFlag(() => _panel!.DrawLights = value);
    partial void OnDrawNormalsChanged(bool value) => SetDrawFlag(() => _panel!.DrawNormals = value);
    partial void OnDrawVisibilityBoxChanged(bool value) => SetDrawFlag(() => _panel!.DrawVisibilityBox = value);
    partial void OnDrawCollisionBoxChanged(bool value) => SetDrawFlag(() => _panel!.DrawCollisionBox = value);

    private void SetDrawFlag(Action apply)
    {
        if (_initializing || _panel is null)
            return;

        apply();
        _panel.Invalidate();
    }

    // ---- Commands ----

    [RelayCommand]
    private void Save()
    {
        if (_panel is null)
            return;

        ApplyTransform();
        CommitToWad();
    }

    // Moves, turns and scales the mesh as the 3D view shows it.
    private void ApplyTransform()
    {
        if (_panel is not null)
            WadScaleMemory.Transform(_opened, _static, _panel.StaticTransform);
    }

    /// <summary>The working copy of the static, which the editor changes and Save puts into the wad.</summary>
    internal WadStatic WorkingStatic => _static;

    // The part of Save that needs no viewport: the edited copy replaces the object of the wad.
    internal void CommitToWad()
    {
        PutIntoWad();
        RequestClose(true);
    }

    private void PutIntoWad()
    {
        if (_visibilityBoxEdited)
            _static.VisibilityBox = StaticBox.InGameOrder(_static.VisibilityBox);

        if (_collisionBoxEdited)
            _static.CollisionBox = StaticBox.InGameOrder(_static.CollisionBox);

        _wad.Statics.Remove(_static.Id);
        _wad.Statics.Add(_static.Id, _static);
        _static.Version = DataVersion.GetNext();

        _session.Target.Document.MarkUnsaved();
    }

    [RelayCommand]
    private void Cancel()
    {
        // Like closing the window, cancel asks what to do with unsaved changes.
        if (CanClose())
            RequestClose(DialogResult == true);
    }

    /// <summary>Asks about unsaved changes, and returns false to keep the window open.</summary>
    public override bool CanClose()
    {
        if (DialogResult == true || _openedState is null || GetState().Equals(_openedState))
            return true;

        var answer = UserDialogs.Show(Owner, AppLocalization.Instance["WadTool.StaticEditor.MsgUnsavedChanges"],
            "Confirm", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

        if (answer is not (MessageBoxOutcome.Yes or MessageBoxOutcome.No))
            return false;

        if (answer == MessageBoxOutcome.Yes)
        {
            ApplyTransform();
            PutIntoWad();
        }

        RecordResult(answer == MessageBoxOutcome.Yes);

        return true;
    }

    [RelayCommand]
    private void CalculateVisibilityBox()
    {
        SetVisibilityBox(BoxAroundMesh());
        _history.Commit();
    }

    [RelayCommand]
    private void ClearVisibilityBox()
    {
        SetVisibilityBox(new BoundingBox());
        _history.Commit();
    }

    [RelayCommand]
    private void FixVisibilityBox()
    {
        SetVisibilityBox(StaticBox.InGameOrder(_static.VisibilityBox));
        _history.Commit();
    }

    [RelayCommand]
    private void CalculateCollisionBox()
    {
        SetCollisionBox(BoxAroundMesh());
        _history.Commit();
    }

    [RelayCommand]
    private void ClearCollisionBox()
    {
        SetCollisionBox(new BoundingBox());
        _history.Commit();
    }

    [RelayCommand]
    private void FixCollisionBox()
    {
        SetCollisionBox(StaticBox.InGameOrder(_static.CollisionBox));
        _history.Commit();
    }

    [RelayCommand]
    private void ResetTranslation()
    {
        if (_panel is null)
            return;

        _panel.StaticPosition = Vector3.Zero;
        SyncPositionFromPanel();
        _panel.Invalidate();
        _history.Commit();
    }

    [RelayCommand]
    private void ResetRotation()
    {
        if (_panel is null)
            return;

        _panel.StaticRotation = Vector3.Zero;
        _panel.Invalidate();
        _history.Commit();
    }

    [RelayCommand]
    private void ResetScale()
    {
        if (_panel is null)
            return;

        _panel.StaticScale = Vector3.One;
        _panel.Invalidate();
        _history.Commit();
    }

    [RelayCommand]
    private void AddLight()
    {
        if (_panel is null)
            return;

        DrawLights = true;
        _panel.Action = PanelRenderingStaticEditor.StaticEditorAction.PlaceLight;
    }

    [RelayCommand]
    private void DeleteLight()
    {
        if (_panel?.SelectedLight is null)
            return;

        _panel.DeleteLight(_panel.SelectedLight);
    }

    [RelayCommand]
    private void RecalculateNormals()
    {
        if (_static.Mesh is null || _panel is null)
            return;

        _static.Mesh.CalculateNormals();
        _panel.UpdateLights();
        _panel.Invalidate();
        _history.Commit();
    }

    [RelayCommand]
    private void EditMesh()
    {
        if (_panel?.Static?.Mesh is null)
            return;

        WadMesh? edited = _editors.EditMesh(_session, _static.Mesh.Clone(), Owner);
        if (edited is null || edited.HasSameContent(_static.Mesh))
            return;

        _static.Mesh = edited.Clone();
        _panel.UpdateMesh();
        _panel.Invalidate();
        UpdateLightUI();
        _history.Commit();
    }

    [RelayCommand]
    private void ImportMesh()
    {
        if (_panel is null)
            return;

        var mesh = MeshFilePrompts.Import(_wad, _configuration, Notifications, Owner);
        if (mesh is null)
            return;

        ReplaceMesh(mesh);
        SetVisibilityBox(BoxAroundMesh());
        SetCollisionBox(BoxAroundMesh());
        _static.Version = DataVersion.GetNext();

        // Resizes the gizmo to the new mesh and redraws it.
        _panel.UpdateMesh();
        SyncPositionFromPanel();
        UpdateLightUI();
        _history.Commit();
    }

    // Another mesh has its own original size.
    internal void ReplaceMesh(WadMesh mesh)
    {
        _static.Mesh = mesh;
        _static.ScaleNote = null;
    }

    [RelayCommand]
    private void ExportMesh() => MeshFilePrompts.Export(_static.Mesh, _wad, _configuration, Notifications, Owner);

    [RelayCommand]
    private void ResetShatterAttributes()
    {
        _static.Shatter = TrCatalog.IsStaticShatterable(_wad.GameVersion, _static.Id.TypeId);
        _static.ShatterSoundID = -1;
        UpdateShatterUI();
        _history.Commit();
    }

    [RelayCommand]
    private void PlaySound()
    {
        if (_referenceLevel.Level is null || _referenceLevel.Level.Settings.GlobalSoundMap.Count == 0)
            return;

        // HACK: Old shatter sound is hardcoded in both original engines and TEN.
        int soundID = SoundIdIndex > 0 ? SoundIdIndex - 1 : 347;

        var soundInfo = _referenceLevel.Level.Settings.GlobalSoundMap.FirstOrDefault(info => info.Id == soundID);
        if (soundInfo is not null)
            try { WadSoundPlayer.PlaySoundInfo(_referenceLevel.Level, soundInfo); }
            catch (Exception exc)
            {
                _logger.Warn(exc, "Unable to play shatter sound {Id}.", soundID);
            }
    }

    private static IWindowOwner Owner => WPFUtils.GetWindowOwner();
}
