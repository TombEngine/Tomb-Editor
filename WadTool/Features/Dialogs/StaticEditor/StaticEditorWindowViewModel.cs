#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NLog;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using WadTool.Controls;
using WadTool.Notifications;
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
    private readonly WadToolClass _tool;
    private readonly Configuration _configuration;
    private readonly IReferenceLevelService _referenceLevel;
    private readonly IEditorLauncher _editors;
    // Resolved only when the 3D panel attaches, so building the view model needs no Direct3D device.
    private readonly Wad2 _wad;
    private readonly WadStatic _static;

    private PanelRenderingStaticEditor? _panel;
    private bool _initializing = true;
    private bool _suppressLightSelectionSync;

    // Transform
    [ObservableProperty] private double _positionX;
    [ObservableProperty] private double _positionY;
    [ObservableProperty] private double _positionZ;

    // Visibility box
    [ObservableProperty] private double _visBoxMinX, _visBoxMinY, _visBoxMinZ, _visBoxMaxX, _visBoxMaxY, _visBoxMaxZ;

    // Collision box
    [ObservableProperty] private double _colBoxMinX, _colBoxMinY, _colBoxMinZ, _colBoxMaxX, _colBoxMaxY, _colBoxMaxZ;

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
    [ObservableProperty] private bool _drawLights = true;
    [ObservableProperty] private bool _drawNormals;
    [ObservableProperty] private bool _drawVisibilityBox;
    [ObservableProperty] private bool _drawCollisionBox;

    public ObservableCollection<StaticLightItem> Lights { get; } = new();
    public ObservableCollection<string> SoundIds { get; } = new();

    /// <summary>Gets the notifications of the editor, which its window shows as a popup over the 3D view.</summary>
    public NotificationService Notifications { get; } = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="StaticEditorWindowViewModel"/> class over an editor session whose target is the static of a wad. The tool object serves the mesh
    /// file prompts, and the launcher opens the mesh editor on the mesh of the static.
    /// </summary>
    public StaticEditorWindowViewModel(EditorSession session, WadToolClass tool, Configuration configuration, IReferenceLevelService referenceLevel, IEditorLauncher editors, WadStatic staticMesh)
    {
        _session = session;
        _tool = tool;
        _configuration = configuration;
        _referenceLevel = referenceLevel;
        _editors = editors;
        _wad = session.Target.Wad;
        _static = staticMesh.Clone();

        // Clone shares the list of the lights, and its lights, with the object of the wad. The editor changes them in place, so the working copy gets lights of its own: Cancel then leaves
        // the object as it was, and Save puts the edited ones in.
        _static.Lights = [.. staticMesh.Lights.Select(static light => new WadLight(light.Position, light.Radius, light.Intensity))];

        Title = "Static editor";

        SoundIds.Add("Default");
        foreach (var entry in WadSounds.GetFormattedList(_referenceLevel.Level, _wad.GameVersion))
            SoundIds.Add(entry);
    }

    /// <summary>Called by the window once the rendering panel is hosted.</summary>
    public void AttachPanel(PanelRenderingStaticEditor panel)
    {
        _panel = panel;

        panel.InitializeRendering(_configuration, _wad.GameVersion);
        panel.Static = _static;
        panel.DrawGrid = true;
        panel.DrawGizmo = true;
        panel.DrawLights = true;

        _initializing = true;
        SyncVisibilityBoxFromModel();
        SyncCollisionBoxFromModel();
        SyncPositionFromPanel();
        RefreshLightsList();
        UpdateLightUI();
        UpdateShatterUI();
        Ambient = _static.AmbientLight;
        _initializing = false;

        panel.SelectedLightChanged += OnSelectedLightChanged;
        panel.LightsChanged += OnLightsChanged;
    }

    public void Detach()
    {
        if (_panel is null)
            return;

        _panel.SelectedLightChanged -= OnSelectedLightChanged;
        _panel.LightsChanged -= OnLightsChanged;
    }

    /// <summary>Called when the 3D view moved the static (gizmo drag); refreshes the position fields.</summary>
    public void RefreshPositionFromPanel() => SyncPositionFromPanel();

    private void OnSelectedLightChanged(object? sender, EventArgs e)
        => UpdateLightUI();

    private void OnLightsChanged(object? sender, EventArgs e)
    {
        RefreshLightsList();
        UpdateLightUI();
        _static.Version = DataVersion.GetNext();
        _panel?.Invalidate();
    }

    // ---- Transform ----

    partial void OnPositionXChanged(double value) => SetPanelPosition();
    partial void OnPositionYChanged(double value) => SetPanelPosition();
    partial void OnPositionZChanged(double value) => SetPanelPosition();

    private void SetPanelPosition()
    {
        if (_initializing || _panel is null)
            return;

        _panel.StaticPosition = new Vector3((float)PositionX, (float)PositionY, (float)PositionZ);
        _panel.Invalidate();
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
        if (_initializing || _panel is null)
            return;

        // Only the edited component is written, so a box beyond the UI range is not clamped by editing another field.
        _static.VisibilityBox = WithBoxComponent(_static.VisibilityBox, isMax, axis, value);
        _panel.Invalidate();
    }

    private void SyncVisibilityBoxFromModel()
    {
        bool previous = _initializing;
        _initializing = true;
        VisBoxMinX = _static.VisibilityBox.Minimum.X;
        VisBoxMinY = _static.VisibilityBox.Minimum.Y;
        VisBoxMinZ = _static.VisibilityBox.Minimum.Z;
        VisBoxMaxX = _static.VisibilityBox.Maximum.X;
        VisBoxMaxY = _static.VisibilityBox.Maximum.Y;
        VisBoxMaxZ = _static.VisibilityBox.Maximum.Z;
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
        if (_initializing || _panel is null)
            return;

        // Only the edited component is written, so a box beyond the UI range is not clamped by editing another field.
        _static.CollisionBox = WithBoxComponent(_static.CollisionBox, isMax, axis, value);
        _panel.Invalidate();
    }

    private static BoundingBox WithBoxComponent(BoundingBox box, bool isMax, char axis, double value)
    {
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

        return isMax ? new BoundingBox(box.Minimum, corner) : new BoundingBox(corner, box.Maximum);
    }

    private void SyncCollisionBoxFromModel()
    {
        bool previous = _initializing;
        _initializing = true;
        ColBoxMinX = _static.CollisionBox.Minimum.X;
        ColBoxMinY = _static.CollisionBox.Minimum.Y;
        ColBoxMinZ = _static.CollisionBox.Minimum.Z;
        ColBoxMaxX = _static.CollisionBox.Maximum.X;
        ColBoxMaxY = _static.CollisionBox.Maximum.Y;
        ColBoxMaxZ = _static.CollisionBox.Maximum.Z;
        _initializing = previous;
    }

    // ---- Lighting ----

    partial void OnAmbientChanged(double value)
    {
        if (_initializing || _panel is null)
            return;

        _static.AmbientLight = (short)value;
        _panel.UpdateLights();
    }

    partial void OnIntensityChanged(double value)
    {
        if (_initializing || _panel?.SelectedLight is null)
            return;

        _panel.SelectedLight.Intensity = (float)value;
        _panel.UpdateLights();
    }

    partial void OnRadiusChanged(double value)
    {
        if (_initializing || _panel?.SelectedLight is null)
            return;

        _panel.SelectedLight.Radius = (float)value;
        _panel.UpdateLights();
    }

    partial void OnSelectedLightChanged(StaticLightItem? value)
    {
        if (_suppressLightSelectionSync || _panel is null)
            return;

        _panel.SelectedLight = value?.Light;
        _panel.Invalidate();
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
            AddLightEnabled = false;
            DeleteLightEnabled = false;
            IntensityEnabled = false;
            RadiusEnabled = false;
            AmbientEnabled = false;
            LightsEnabled = false;
            RefreshLightsList();
            UpdateLightUI();
        }
        else
        {
            _static.Mesh.LightingType = WadMeshLightingType.VertexColors;
            AddLightEnabled = true;
            DeleteLightEnabled = true;
            IntensityEnabled = true;
            RadiusEnabled = true;
            AmbientEnabled = true;
            LightsEnabled = true;
            UpdateLightUI();
        }

        _panel.Invalidate();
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

        // The index setter is skipped while initializing, so apply the Normals lighting restrictions here.
        if (_static.Mesh.LightingType == WadMeshLightingType.Normals)
        {
            AddLightEnabled = false;
            DeleteLightEnabled = false;
            IntensityEnabled = false;
            RadiusEnabled = false;
            AmbientEnabled = false;
            LightsEnabled = false;
        }

        _initializing = previous;
    }

    // ---- Shatter ----

    partial void OnShatterChanged(bool value)
    {
        if (_initializing)
            return;

        _static.Shatter = value;
        UpdateShatterUI();
    }

    partial void OnSoundIdIndexChanged(int value)
    {
        if (_initializing || value == -1)
            return;

        _static.ShatterSoundID = value - 1;
    }

    private void UpdateShatterUI()
    {
        bool previous = _initializing;
        _initializing = true;

        if (_wad.GameVersion != TRVersion.Game.TombEngine)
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

    partial void OnDrawGridChanged(bool value) => SetDrawFlag(() => _panel!.DrawGrid = value);
    partial void OnDrawGizmoChanged(bool value) => SetDrawFlag(() => _panel!.DrawGizmo = value);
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

        var transform = _panel.GizmoTransform;

        if (transform != Matrix4x4.Identity)
        {
            var mesh = _static.Mesh;
            var rotation = _panel.NormalTransform;

            for (int i = 0; i < mesh.VertexPositions.Count; i++)
                mesh.VertexPositions[i] = Vector3.Transform(mesh.VertexPositions[i], transform);

            for (int i = 0; i < mesh.VertexNormals.Count; i++)
                mesh.VertexNormals[i] = Vector3.TransformNormal(mesh.VertexNormals[i], rotation);

            if (mesh.VertexPositions.Count > 0)
                mesh.BoundingBox = mesh.CalculateBoundingBox();

            var sphere = mesh.BoundingSphere;
            mesh.BoundingSphere = new BoundingSphere(Vector3.Transform(sphere.Center, transform), sphere.Radius * _panel.StaticScale);
        }

        CommitToWad();
    }

    /// <summary>The working copy of the static, which the editor changes and Save puts into the wad.</summary>
    internal WadStatic WorkingStatic => _static;

    // The part of Save that needs no viewport: the edited copy replaces the object of the wad.
    internal void CommitToWad()
    {
        _wad.Statics.Remove(_static.Id);
        _wad.Statics.Add(_static.Id, _static);
        _static.Version = DataVersion.GetNext();

        _session.Target.Document.MarkUnsaved();

        RequestClose(true);
    }

    [RelayCommand]
    private void Cancel() => RequestClose(false);

    [RelayCommand]
    private void CalculateVisibilityBox()
    {
        if (_panel is null)
            return;

        _static.VisibilityBox = _static.Mesh.CalculateBoundingBox(_panel.GizmoTransform);
        SyncVisibilityBoxFromModel();
        _panel.Invalidate();
    }

    [RelayCommand]
    private void ClearVisibilityBox()
    {
        _static.VisibilityBox = new BoundingBox();
        SyncVisibilityBoxFromModel();
        _panel?.Invalidate();
    }

    [RelayCommand]
    private void CalculateCollisionBox()
    {
        if (_panel is null)
            return;

        _static.CollisionBox = _static.Mesh.CalculateBoundingBox(_panel.GizmoTransform);
        SyncCollisionBoxFromModel();
        _panel.Invalidate();
    }

    [RelayCommand]
    private void ClearCollisionBox()
    {
        _static.CollisionBox = new BoundingBox();
        SyncCollisionBoxFromModel();
        _panel?.Invalidate();
    }

    [RelayCommand]
    private void ResetTranslation()
    {
        if (_panel is null)
            return;

        _panel.StaticPosition = Vector3.Zero;
        SyncPositionFromPanel();
        _panel.Invalidate();
    }

    [RelayCommand]
    private void ResetRotation()
    {
        if (_panel is null)
            return;

        _panel.StaticRotation = Vector3.Zero;
        _panel.Invalidate();
    }

    [RelayCommand]
    private void ResetScale()
    {
        if (_panel is null)
            return;

        _panel.StaticScale = 1.0f;
        _panel.Invalidate();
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
    }

    [RelayCommand]
    private void EditMesh()
    {
        if (_panel?.Static?.Mesh is null)
            return;

        WadMesh? edited = _editors.EditMesh(_session, _static.Mesh.Clone(), Owner);
        if (edited is null)
            return;

        _static.Mesh = edited.Clone();
        _panel.UpdateMesh();
        _panel.Invalidate();
        UpdateLightUI();
    }

    [RelayCommand]
    private void ImportMesh()
    {
        if (_panel is null)
            return;

        var mesh = WadActions.ImportMesh(_tool, _configuration, Notifications, Owner);
        if (mesh is null)
            return;

        _static.Mesh = mesh;
        _static.VisibilityBox = _static.Mesh.CalculateBoundingBox(_panel.GizmoTransform);
        _static.CollisionBox = _static.Mesh.CalculateBoundingBox(_panel.GizmoTransform);
        _static.Version = DataVersion.GetNext();

        _panel.Invalidate();
        SyncPositionFromPanel();
        SyncCollisionBoxFromModel();
        SyncVisibilityBoxFromModel();
        UpdateLightUI();
    }

    [RelayCommand]
    private void ExportMesh() => WadActions.ExportMesh(_static.Mesh, _tool, _configuration, Notifications, Owner);

    [RelayCommand]
    private void ResetShatterAttributes()
    {
        _static.Shatter = TrCatalog.IsStaticShatterable(_wad.GameVersion, _static.Id.TypeId);
        _static.ShatterSoundID = -1;
        UpdateShatterUI();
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
