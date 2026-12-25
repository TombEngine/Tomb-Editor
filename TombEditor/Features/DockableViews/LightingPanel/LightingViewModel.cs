#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Linq;
using System.Numerics;
using System.Windows.Input;
using System.Windows.Media;
using TombEditor.Commands.Lights;
using TombEditor.Lights;
using TombLib.LevelData;
using TombLib.LevelData.Lighting;
using TombLib.WPF;

namespace TombEditor.Features.DockableViews.LightingPanel;

public partial class LightingViewModel : ObservableObject
{
    private readonly Editor _editor;

    // Light type items matching LightType enum order: Point, Shadow, Spot, Effect, Sun, FogBulb.
    public int SelectedLightType
    {
        get => (int)(_editor.SelectedObject is LightInstance light ? light.Type : (LightType)_lastSelectedLightType);
        set
        {
            _lastSelectedLightType = value;
            Update((LightType)value, static (light, type) => light.Type == type, static (light, type) => light.Type = type);
        }
    }

    public int SelectedLightQuality
    {
        get => (int)(_editor.SelectedObject is LightInstance light ? light.Quality : 0);
        set => Update((LightQuality)value, static (light, quality) => light.Quality == quality, static (light, quality) => light.Quality = quality);
    }

    public Color LightColor
    {
        get
        {
            if (_editor.SelectedObject is LightInstance light)
                return new Vector4(light.Color * 0.5f, 1.0f).ToWPFColor();

            return Colors.Transparent;
        }
    }

    public decimal Intensity
    {
        get => (decimal)(_editor.SelectedObject is LightInstance light ? light.Intensity : 0);
        set => Update((float)value, static (l, v) => CompareRounded(l.Intensity, v, 2), static (l, v) => l.Intensity = v);
    }

    public decimal InnerRange
    {
        get => (decimal)(_editor.SelectedObject is LightInstance light && LightTypeTraits.HasInnerRange(light.Type) ? light.InnerRange : 0);
        set => Update((float)value, static (l, v) => CompareRounded(l.InnerRange, v, 2), static (l, v) => l.InnerRange = v);
    }

    public decimal OuterRange
    {
        get => (decimal)(_editor.SelectedObject is LightInstance light && LightTypeTraits.HasOuterRange(light.Type) ? light.OuterRange : 0);
        set => Update((float)value, static (l, v) => CompareRounded(l.OuterRange, v, 2), static (l, v) => l.OuterRange = v);
    }

    public decimal InnerAngle
    {
        get => (decimal)(_editor.SelectedObject is LightInstance light && LightTypeTraits.HasConeAngles(light.Type) ? light.InnerAngle : 0);
        set => Update((float)value, static (l, v) => CompareRounded(l.InnerAngle, v, 2), static (l, v) => l.InnerAngle = v);
    }

    public decimal OuterAngle
    {
        get => (decimal)(_editor.SelectedObject is LightInstance light && LightTypeTraits.HasConeAngles(light.Type) ? light.OuterAngle : 0);
        set => Update((float)value, static (l, v) => CompareRounded(l.OuterAngle, v, 2), static (l, v) => l.OuterAngle = v);
    }

    public decimal DirectionY
    {
        get => (decimal)(_editor.SelectedObject is LightInstance light && LightTypeTraits.HasDirection(light.Type) ? light.RotationY : 0);
        set => Update((float)value, static (l, v) => CompareRounded(l.RotationY, v, 2), static (l, v) => l.RotationY = v);
    }

    public decimal DirectionX
    {
        get => (decimal)(_editor.SelectedObject is LightInstance light && LightTypeTraits.HasDirection(light.Type) ? light.RotationX : 0);
        set => Update((float)value, static (l, v) => CompareRounded(l.RotationX, v, 2), static (l, v) => l.RotationX = v);
    }

    public bool LightEnabled
    {
        get => _editor.SelectedObject is LightInstance light && light.Enabled;
        set => Update(value, static (l, v) => l.Enabled == v, static (l, v) => l.Enabled = v);
    }

    public bool ObstructedByGeometry
    {
        get => _editor.SelectedObject is LightInstance light && light.IsObstructedByRoomGeometry;
        set => Update(value, static (l, v) => l.IsObstructedByRoomGeometry == v, static (l, v) => l.IsObstructedByRoomGeometry = v);
    }

    public bool CastsShadow
    {
        get => _editor.SelectedObject is LightInstance light && light.CastDynamicShadows;
        set => Update(value, static (l, v) => l.CastDynamicShadows == v, static (l, v) => l.CastDynamicShadows = v, updateLighting: false);
    }

    public bool StaticallyUsed
    {
        get => _editor.SelectedObject is LightInstance light && light.IsStaticallyUsed;
        set => Update(value, static (l, v) => l.IsStaticallyUsed == v, static (l, v) => l.IsStaticallyUsed = v);
    }

    public bool DynamicallyUsed
    {
        get => _editor.SelectedObject is LightInstance light && light.IsDynamicallyUsed;
        set => Update(value, static (l, v) => l.IsDynamicallyUsed == v, static (l, v) => l.IsDynamicallyUsed = v, updateLighting: false);
    }

    public bool UsedForImportedGeometry
    {
        get => _editor.SelectedObject is LightInstance light && light.IsUsedForImportedGeometry;
        set => Update(value, static (l, v) => l.IsUsedForImportedGeometry == v, static (l, v) => l.IsUsedForImportedGeometry = v, updateLighting: false);
    }

    // Enabled state for controls.
    [ObservableProperty] private bool _hasLight;

    [ObservableProperty] private bool _canEditInRange;
    [ObservableProperty] private bool _canEditOutRange;
    [ObservableProperty] private bool _canEditInOutAngle;
    [ObservableProperty] private bool _canEditDirection;
    [ObservableProperty] private bool _canCastShadows;
    [ObservableProperty] private bool _canCastDynamicShadows;
    [ObservableProperty] private bool _canIlluminateGeometry;
    [ObservableProperty] private bool _canEditQuality;

    public ICommand AddLightCommand { get; }

    private int _lastSelectedLightType;

    public LightingViewModel(Editor editor)
    {
        _editor = editor;
        _editor.EditorEventRaised += EditorEventRaised;

        AddLightCommand = new RelayCommand(PlaceSelectedLightType);

        RefreshLightState();
    }

    public void Cleanup()
    {
        _editor.EditorEventRaised -= EditorEventRaised;
    }

    [RelayCommand]
    private void EditLightColor()
    {
        if (_editor.SelectedObject is LightInstance light)
            _editor.Service<LightEdits>().PickColor(light);
    }

    private void EditorEventRaised(IEditorEvent obj)
    {
        if (obj is Editor.InitEvent or
            Editor.GameVersionChangedEvent or
            Editor.LevelChangedEvent or
            Editor.ObjectChangedEvent or
            Editor.SelectedObjectChangedEvent)
            RefreshLightState();
    }

    private void RefreshLightState()
    {
        var light = _editor.SelectedObject as LightInstance;

        HasLight = light is not null;

        // The type combo always shows the selected light's type, and placing a light uses it.
        if (light is not null)
            _lastSelectedLightType = (int)light.Type;

        CanEditInRange = light is not null && LightTypeTraits.HasInnerRange(light.Type);
        CanEditOutRange = light is not null && LightTypeTraits.HasOuterRange(light.Type);
        CanEditInOutAngle = light is not null && LightTypeTraits.HasConeAngles(light.Type);
        CanEditDirection = light is not null && LightTypeTraits.HasDirection(light.Type);
        CanCastShadows = light is not null && LightTypeTraits.CanBeObstructed(light.Type);
        CanCastDynamicShadows = light is not null && _editor.Level.Settings.Engine.Lights.DynamicShadowCasters.Contains(light.Type);
        CanIlluminateGeometry = light is not null && LightTypeTraits.HasUsageSwitches(light.Type);
        CanEditQuality = light is not null;

        OnPropertyChanged(nameof(SelectedLightType));
        OnPropertyChanged(nameof(SelectedLightQuality));
        OnPropertyChanged(nameof(LightColor));
        OnPropertyChanged(nameof(Intensity));
        OnPropertyChanged(nameof(InnerRange));
        OnPropertyChanged(nameof(OuterRange));
        OnPropertyChanged(nameof(InnerAngle));
        OnPropertyChanged(nameof(OuterAngle));
        OnPropertyChanged(nameof(DirectionY));
        OnPropertyChanged(nameof(DirectionX));
        OnPropertyChanged(nameof(LightEnabled));
        OnPropertyChanged(nameof(ObstructedByGeometry));
        OnPropertyChanged(nameof(CastsShadow));
        OnPropertyChanged(nameof(StaticallyUsed));
        OnPropertyChanged(nameof(DynamicallyUsed));
        OnPropertyChanged(nameof(UsedForImportedGeometry));
    }

    private void PlaceSelectedLightType()
    {
        LightInteractiveCommands.BeginPlacement(_editor, (LightType)_lastSelectedLightType);
    }

    private void Update<T>(T value, Func<LightInstance, T, bool> has, Action<LightInstance, T> set, bool updateLighting = true)
    {
        if (_editor.SelectedObject is LightInstance light)
            _editor.Service<LightEdits>().Set(light, value, has, set, relight: updateLighting);
    }

    private static bool CompareRounded(float first, float second, int decimalPlaces)
    {
        float multiplier = (float)Math.Pow(10, decimalPlaces);
        return Math.Round(first * multiplier) == Math.Round(second * multiplier);
    }
}
