#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Numerics;
using System.Windows.Media;
using TombEditor.Objects;
using TombLib.LevelData;
using TombLib.LevelData.ObjectProperties;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.Static;

public partial class StaticWindowViewModel : DialogViewModel
{
    private readonly StaticInstance _staticMesh;
    private readonly Editor _editor;
    private readonly IMessageService _messageService;
    private readonly ILocalizationService _localizationService;

    private readonly Vector3 _originalColor;
    private short _newOcb;
    private bool _isApplying;

    [ObservableProperty] private string _ocbText;

    // Standard flag bits (non-scalable mode).
    [ObservableProperty] private bool _burnLaraOnCollision;
    [ObservableProperty] private bool _damageLaraOnContact;
    [ObservableProperty] private bool _disableCollision;
    [ObservableProperty] private bool _explodeKillingOnCollision;
    [ObservableProperty] private bool _glassTransparency;
    [ObservableProperty] private bool _hardShatter;
    [ObservableProperty] private bool _heavyTriggerOnCollision;
    [ObservableProperty] private bool _hugeCollision;
    [ObservableProperty] private bool _iceTransparency;
    [ObservableProperty] private bool _poisonLaraOnCollision;

    // SpecificShatter (>= 4096) is available regardless of Scalable mode.
    [ObservableProperty] private bool _specificShatter;

    // When Scalable is on, the standard flag bits are disabled and ScalableValue 0..1023 is packed instead.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StandardFlagsEnabled))]
    private bool _scalable;

    [ObservableProperty] private int _scalableValue;

    [ObservableProperty] private Color _displayColor;

    public bool StandardFlagsEnabled => !Scalable;

    public bool CanBeColored { get; }

    public StaticWindowViewModel(
        StaticInstance staticMesh,
        Editor? editor = null,
        IMessageService? messageService = null,
        ILocalizationService? localizationService = null)
    {
        _staticMesh = staticMesh;
        _editor = editor ?? Editor.Instance;
        _newOcb = staticMesh.Ocb;
        _ocbText = staticMesh.Ocb.ToString();
        _originalColor = staticMesh.Color;
        CanBeColored = staticMesh.CanBeColored();

        _messageService = ServiceLocator.ResolveService(messageService);
        _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        _displayColor = (staticMesh.Color * 0.5f).ToClampedWPFColor();

        DecodeOcb();
    }

    partial void OnOcbTextChanged(string value)
    {
        if (_isApplying)
            return;

        if (short.TryParse(value, out short parsed))
        {
            _newOcb = parsed;
            DecodeOcb();
        }
        else
        {
            // The text is reset from the check boxes when it is not a valid number.
            EncodeOcb();
        }
    }

    partial void OnBurnLaraOnCollisionChanged(bool value) => EncodeOcbIfNotApplying();
    partial void OnDamageLaraOnContactChanged(bool value) => EncodeOcbIfNotApplying();
    partial void OnDisableCollisionChanged(bool value) => EncodeOcbIfNotApplying();
    partial void OnExplodeKillingOnCollisionChanged(bool value) => EncodeOcbIfNotApplying();
    partial void OnGlassTransparencyChanged(bool value) => EncodeOcbIfNotApplying();
    partial void OnHardShatterChanged(bool value) => EncodeOcbIfNotApplying();
    partial void OnHeavyTriggerOnCollisionChanged(bool value) => EncodeOcbIfNotApplying();
    partial void OnHugeCollisionChanged(bool value) => EncodeOcbIfNotApplying();
    partial void OnIceTransparencyChanged(bool value) => EncodeOcbIfNotApplying();
    partial void OnPoisonLaraOnCollisionChanged(bool value) => EncodeOcbIfNotApplying();
    partial void OnSpecificShatterChanged(bool value) => EncodeOcbIfNotApplying();
    partial void OnScalableChanged(bool value) => EncodeOcbIfNotApplying();
    partial void OnScalableValueChanged(int value) => EncodeOcbIfNotApplying();

    private void EncodeOcbIfNotApplying()
    {
        if (!_isApplying)
            EncodeOcb();
    }

    private void EncodeOcb()
    {
        var flags = StaticMeshFlags.None;

        if (SpecificShatter) flags |= StaticMeshFlags.SpecificShatter;
        if (Scalable) flags |= StaticMeshFlags.Scalable;
        if (BurnLaraOnCollision) flags |= StaticMeshFlags.BurnLaraOnCollision;
        if (DamageLaraOnContact) flags |= StaticMeshFlags.DamageLaraOnCollision;
        if (DisableCollision) flags |= StaticMeshFlags.DisableCollision;
        if (ExplodeKillingOnCollision) flags |= StaticMeshFlags.ExplodeKillingOnCollision;
        if (GlassTransparency) flags |= StaticMeshFlags.GlassTrasparency;
        if (HardShatter) flags |= StaticMeshFlags.HardShatter;
        if (HeavyTriggerOnCollision) flags |= StaticMeshFlags.EnableHeavyTriggerOnCollision;
        if (HugeCollision) flags |= StaticMeshFlags.HugeCollision;
        if (IceTransparency) flags |= StaticMeshFlags.IceTrasparency;
        if (PoisonLaraOnCollision) flags |= StaticMeshFlags.PoisonLaraOnCollision;

        _newOcb = NgStaticMeshOcb.Encode(_newOcb, flags, ScalableValue);

        _isApplying = true;
        OcbText = _newOcb.ToString();
        _isApplying = false;
    }

    private void DecodeOcb()
    {
        _isApplying = true;

        BurnLaraOnCollision = NgStaticMeshOcb.Has(_newOcb, StaticMeshFlags.BurnLaraOnCollision);
        DamageLaraOnContact = NgStaticMeshOcb.Has(_newOcb, StaticMeshFlags.DamageLaraOnCollision);
        DisableCollision = NgStaticMeshOcb.Has(_newOcb, StaticMeshFlags.DisableCollision);
        ExplodeKillingOnCollision = NgStaticMeshOcb.Has(_newOcb, StaticMeshFlags.ExplodeKillingOnCollision);
        GlassTransparency = NgStaticMeshOcb.Has(_newOcb, StaticMeshFlags.GlassTrasparency);
        HardShatter = NgStaticMeshOcb.Has(_newOcb, StaticMeshFlags.HardShatter);
        HeavyTriggerOnCollision = NgStaticMeshOcb.Has(_newOcb, StaticMeshFlags.EnableHeavyTriggerOnCollision);
        HugeCollision = NgStaticMeshOcb.Has(_newOcb, StaticMeshFlags.HugeCollision);
        IceTransparency = NgStaticMeshOcb.Has(_newOcb, StaticMeshFlags.IceTrasparency);
        PoisonLaraOnCollision = NgStaticMeshOcb.Has(_newOcb, StaticMeshFlags.PoisonLaraOnCollision);
        SpecificShatter = NgStaticMeshOcb.Has(_newOcb, StaticMeshFlags.SpecificShatter);
        Scalable = NgStaticMeshOcb.Has(_newOcb, StaticMeshFlags.Scalable);

        if (Scalable)
            ScalableValue = NgStaticMeshOcb.ScaleOf(_newOcb);

        _isApplying = false;
    }

    [RelayCommand]
    private void Confirm()
    {
        if (!short.TryParse(OcbText, out short ocb))
        {
            _messageService.ShowError(_localizationService["InvalidOcbMessage"]);
            return;
        }

        _staticMesh.Ocb = ocb;
        RequestClose(true);
    }

    [RelayCommand]
    private void Cancel()
        => RequestClose(false);

    /// <summary>
    /// Takes back the color that was tried out when the window closes without confirmation.
    /// </summary>
    public override void OnClosed()
    {
        if (DialogResult is not true && _staticMesh.Color != _originalColor)
            _editor.Service<ObjectColors>().Apply(_staticMesh, _originalColor);
    }

    // The window takes the color along when it is accepted (see ObjectWindowEditing), so picking one is no step of its own.
    [RelayCommand]
    private void PickColor()
        => _editor.Service<ObjectColors>().Pick(_staticMesh, newColor => DisplayColor = newColor.ToWPFColor(), recordUndo: false);
}
