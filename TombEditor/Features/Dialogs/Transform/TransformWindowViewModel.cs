#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Linq;
using System.Numerics;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombEditor.Modes;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Wad.Catalog;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.Transform;

internal partial class TransformWindowViewModel : DialogViewModel
{
    private readonly PositionBasedObjectInstance _instance;
    private readonly EditorUndoManager _history;
    private readonly ILevelDocument _document;
    private readonly ILevelLighting _lighting;
    private readonly IModeService _modes;
    private readonly EditorUndoRedoInstance _undoStep;

    private readonly Vector3 _backupPosition;
    private readonly Vector3 _backupRotation;
    private readonly Vector3 _backupScale;

    private bool _loading;
    private bool _lightingUpdatePending;
    private bool _dataRestored;

    [ObservableProperty] private decimal _translationX;
    [ObservableProperty] private decimal _translationY;
    [ObservableProperty] private decimal _translationZ;

    [ObservableProperty] private decimal _rotationX;
    [ObservableProperty] private decimal _rotationY;
    [ObservableProperty] private decimal _rotationZ;

    [ObservableProperty] private decimal _scaleX;
    [ObservableProperty] private decimal _scaleY;
    [ObservableProperty] private decimal _scaleZ;

    public bool IsRotationYEnabled { get; }
    public bool IsRotationXEnabled { get; }
    public bool IsRotationZEnabled { get; }
    public bool IsScaleEnabled { get; }

    /// <summary>Gets a value indicating whether the object has a size, with a length for each axis, in place of a scale.</summary>
    public bool HasSize { get; }

    /// <summary>Gets the name of the row of the scale or the size.</summary>
    public string ScaleLabel { get; }

    /// <summary>Gets the smallest scale or length that the object takes.</summary>
    public decimal ScaleMinimum => HasSize ? (decimal)BoxVolumeInstance.MinSize : 0m;

    /// <summary>Gets the largest scale or length that the object takes.</summary>
    public decimal ScaleMaximum => HasSize ? (decimal)BoxVolumeInstance.MaxSize : int.MaxValue;

    /// <summary>Gets the small step of the scale or the size.</summary>
    public decimal ScaleIncrement => HasSize ? 1m : 0.1m;

    /// <summary>Gets the large step of the scale or the size.</summary>
    public decimal ScaleLargeIncrement => HasSize ? 16m : 1m;

    public TransformWindowViewModel(
        PositionBasedObjectInstance instance,
        LevelSession session,
        EditorUndoManager history,
        ILevelDocument document,
        ILevelLighting lighting,
        IModeService modes,
        ILocalizationService? localizationService = null)
    {
        _instance = instance;
        _history = history;
        _document = document;
        _lighting = lighting;
        _modes = modes;
        ILocalizationService text = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        _undoStep = history.CreateObjectTransformed(instance);
        _backupPosition = instance.Position;
        _backupScale = GetScaleOfInstance();
        _backupRotation = new Vector3(
            instance is IRotateableYX rotYX ? rotYX.RotationX : 0.0f,
            instance is IRotateableY rotY ? rotY.RotationY : 0.0f,
            instance is IRotateableYXRoll rotYXR ? rotYXR.Roll : 0.0f);

        IsRotationYEnabled = instance is IRotateableY;

        if (instance is MoveableInstance moveable)
        {
            bool freelyRotateable = TrCatalog.IsFreelyRotateable(session.Level.Settings.GameVersion, moveable.WadObjectId.TypeId);
            IsRotationXEnabled = freelyRotateable;
            IsRotationZEnabled = freelyRotateable;
        }
        else
        {
            IsRotationXEnabled = instance is IRotateableYX;
            IsRotationZEnabled = instance is IRotateableYXRoll;
        }

        // Where static meshes have no scale of their own, they are only scaled when they are stamped.
        HasSize = instance is ISizeable;
        IsScaleEnabled = HasSize || (instance is IScaleable && !(instance is StaticInstance && !session.Level.Settings.Engine.Objects.HasStaticScale));
        ScaleLabel = text[HasSize ? "Size" : "Scale"];

        LoadFromInstance();
    }

    private void LoadFromInstance()
    {
        _loading = true;

        TranslationX = (decimal)_instance.Position.X + _instance.Room.Position.X * (int)Level.SectorSizeUnit;
        TranslationY = (decimal)-(_instance.Position.Y + _instance.Room.Position.Y);
        TranslationZ = (decimal)_instance.Position.Z + _instance.Room.Position.Z * (int)Level.SectorSizeUnit;

        if (_instance is IRotateableY rotY)
            RotationY = (decimal)rotY.RotationY;

        if (_instance is IRotateableYX rotYX)
            RotationX = (decimal)rotYX.RotationX;

        if (_instance is IRotateableYXRoll rotYXR)
            RotationZ = (decimal)rotYXR.Roll;

        if (_instance is IScaleable or ISizeable)
        {
            Vector3 scale = GetScaleOfInstance();
            ScaleX = (decimal)scale.X;
            ScaleY = (decimal)scale.Y;
            ScaleZ = (decimal)scale.Z;
        }

        _loading = false;
    }

    private Vector3 GetScaleOfInstance() => _instance switch
    {
        IScaleable scaleable => new Vector3(scaleable.Scale),
        ISizeable sizeable => sizeable.Size,
        _ => Vector3.One
    };

    private void SetScaleOfInstance(Vector3 scale)
    {
        if (_instance is IScaleable scaleable)
            scaleable.Scale = scale.X;
        else if (_instance is ISizeable sizeable)
            sizeable.Size = scale;
    }

    // Other objects have neither a scale nor a size, and the fields show nothing of them.
    private bool HasOtherScale(Vector3 scale)
        => _instance is IScaleable or ISizeable && GetScaleOfInstance() != scale;

    private Vector3 ScaleOfFields => new((float)ScaleX, (float)ScaleY, (float)ScaleZ);

    // Changes apply on each numeric value change so the user sees the live result
    // before pressing OK: every value change after construction commits to the instance.
    // OK makes one undo step of all of them.

    partial void OnTranslationXChanged(decimal value) => CommitIfReady();
    partial void OnTranslationYChanged(decimal value) => CommitIfReady();
    partial void OnTranslationZChanged(decimal value) => CommitIfReady();
    partial void OnRotationXChanged(decimal value) => CommitIfReady();
    partial void OnRotationYChanged(decimal value) => CommitIfReady();
    partial void OnRotationZChanged(decimal value) => CommitIfReady();

    partial void OnScaleXChanged(decimal value)
    {
        if (_loading)
            return;

        if (!HasSize)
        {
            // An object has the same scale along all axes.
            _loading = true;
            ScaleY = value;
            ScaleZ = value;
            _loading = false;
        }

        CommitIfReady();
    }

    partial void OnScaleYChanged(decimal value) => CommitIfReady();
    partial void OnScaleZChanged(decimal value) => CommitIfReady();

    private void CommitIfReady()
    {
        if (_loading || !HasPendingChanges())
            return;

        SaveToInstance();

        if (_modes.ShouldRelight())
        {
            _lighting.UpdateRooms(LitRooms.Of(_instance).OfType<Room>());
            _lightingUpdatePending = false;
        }
        else if (LitRooms.Of(_instance).Any())
        {
            _lightingUpdatePending = true;
            ForgetWaitingLight();
        }

        _document.AnnounceObjectChange(_instance, ObjectChangeType.Change);
    }

    private void SaveToInstance()
    {
        _instance.Position = new Vector3(
            (float)TranslationX - _instance.Room.Position.X * (int)Level.SectorSizeUnit,
            (float)-TranslationY - _instance.Room.Position.Y,
            (float)TranslationZ - _instance.Room.Position.Z * (int)Level.SectorSizeUnit);

        if (_instance is IRotateableY rotY)
            rotY.RotationY = (float)RotationY;

        if (_instance is IRotateableYX rotYX)
            rotYX.RotationX = (float)RotationX;

        if (_instance is IRotateableYXRoll rotYXR)
            rotYXR.Roll = (float)RotationZ;

        SetScaleOfInstance(ScaleOfFields);
    }

    private bool HasPendingChanges() =>
        _instance.Position != new Vector3(
            (float)TranslationX - _instance.Room.Position.X * (int)Level.SectorSizeUnit,
            (float)-TranslationY - _instance.Room.Position.Y,
            (float)TranslationZ - _instance.Room.Position.Z * (int)Level.SectorSizeUnit) ||
        HasOtherScale(ScaleOfFields) ||
        _instance is IRotateableY rotateableY && rotateableY.RotationY != (float)RotationY ||
        _instance is IRotateableYX rotateableYX && rotateableYX.RotationX != (float)RotationX ||
        _instance is IRotateableYXRoll rotateableYXRoll && rotateableYXRoll.Roll != (float)RotationZ;

    private bool HasTransformChangedFromBackup() =>
        _instance.Position != _backupPosition ||
        HasOtherScale(_backupScale) ||
        _instance is IRotateableY rotateableY && rotateableY.RotationY != _backupRotation.Y ||
        _instance is IRotateableYX rotateableYX && rotateableYX.RotationX != _backupRotation.X ||
        _instance is IRotateableYXRoll rotateableYXRoll && rotateableYXRoll.Roll != _backupRotation.Z;

    [RelayCommand]
    private void Confirm()
    {
        CommitIfReady();

        // Nothing changed means no pending relight; otherwise relight once.
        if (!HasTransformChangedFromBackup())
            _lightingUpdatePending = false;
        else if (_lightingUpdatePending)
        {
            _lighting.UpdateRooms(LitRooms.Of(_instance).OfType<Room>());

            // The light that was read after the last number is the old one: a room that was lit kept it until now.
            _document.AnnounceObjectChange(_instance, ObjectChangeType.Change);
        }

        _lightingUpdatePending = false;

        if (_undoStep.HasChanged())
            _history.Push(_undoStep);

        RequestClose(true);
    }

    /// <summary>
    /// Restores the original transform when the window closes without confirmation.
    /// </summary>
    public override void OnClosed()
    {
        if (DialogResult is not true)
            RestoreData();
    }

    [RelayCommand]
    private void Cancel()
    {
        RestoreData();
        RequestClose(false);
    }

    private void RestoreData()
    {
        if (_dataRestored)
            return;

        bool changed = HasTransformChangedFromBackup();
        _instance.Position = _backupPosition;

        SetScaleOfInstance(_backupScale);

        if (_instance is IRotateableY rotY)
            rotY.RotationY = _backupRotation.Y;

        if (_instance is IRotateableYX rotYX)
            rotYX.RotationX = _backupRotation.X;

        if (_instance is IRotateableYXRoll rotYXR)
            rotYXR.Roll = _backupRotation.Z;

        if (changed && _modes.ShouldRelight())
            _lighting.UpdateRooms(LitRooms.Of(_instance).OfType<Room>());
        else if (changed)
            ForgetWaitingLight();

        _lightingUpdatePending = false;
        _dataRestored = true;

        if (changed)
            _document.AnnounceObjectChange(_instance, ObjectChangeType.Change);
    }

    // A room that waits for its light keeps the one that was read of it, which is old now. A room that is lit is only called outdated by OK, so a cancel leaves it lit.
    private void ForgetWaitingLight()
    {
        foreach (Room room in LitRooms.Of(_instance))
        {
            if (room.PendingRelight)
                room.InvalidateLighting();
        }
    }
}
