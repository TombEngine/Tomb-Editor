#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Numerics;
using System.Windows.Media;
using TombEditor.Lighting;
using TombEditor.Objects;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.Moveable;

internal partial class MoveableWindowViewModel : DialogViewModel
{
    private readonly MoveableInstance _moveable;
    private readonly ObjectColors _colors;
    private readonly IMessageService _messageService;
    private readonly ILocalizationService _localizationService;

    private readonly Vector3 _originalColor;

    [ObservableProperty] private string _ocbText;
    [ObservableProperty] private bool _bit1;
    [ObservableProperty] private bool _bit2;
    [ObservableProperty] private bool _bit3;
    [ObservableProperty] private bool _bit4;
    [ObservableProperty] private bool _bit5;
    [ObservableProperty] private bool _invisible;
    [ObservableProperty] private bool _clearBody;
    [ObservableProperty] private Color _displayColor;

    public bool IsOcbEnabled { get; }
    public bool CanBeColored { get; }
    public string ClearBodyLabel { get; }

    public MoveableWindowViewModel(
        MoveableInstance moveable,
        LevelSession session,
        ObjectColors colors,
        IMessageService? messageService = null,
        ILocalizationService? localizationService = null)
    {
        _moveable = moveable;
        _colors = colors;
        _messageService = ServiceLocator.ResolveService(messageService);
        _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        IsOcbEnabled = session.Level.Settings.Engine.Objects.HasMoveableOcb;

        ClearBodyLabel = session.Level.Settings.Engine.Objects.HasNoReflectionFlag
            ? _localizationService["NoReflection"]
            : _localizationService["ClearBody"];

        _originalColor = moveable.Color;
        CanBeColored = moveable.CanBeColored();

        _ocbText = moveable.Ocb.ToString();
        _bit1 = (moveable.CodeBits & (1 << 0)) != 0;
        _bit2 = (moveable.CodeBits & (1 << 1)) != 0;
        _bit3 = (moveable.CodeBits & (1 << 2)) != 0;
        _bit4 = (moveable.CodeBits & (1 << 3)) != 0;
        _bit5 = (moveable.CodeBits & (1 << 4)) != 0;
        _invisible = moveable.Invisible;
        _clearBody = moveable.ClearBody;

        // The display swatch shows the color halved, because the stored color ranges up to 2.
        _displayColor = moveable.Color.ToShownColor().ToClampedWPFColor();
    }

    [RelayCommand]
    private void ResetTint()
    {
        DisplayColor = Colors.Gray;
        _colors.Apply(_moveable, ColorToVector3(Colors.Gray).ToStoredColor());
    }

    // The window takes the color along when it is accepted (see ObjectWindowEditing), so picking one is no step of its own.
    [RelayCommand]
    private void PickColor()
        => _colors.Pick(_moveable, newColor => DisplayColor = newColor.ToWPFColor(), recordUndo: false);

    [RelayCommand]
    private void Confirm()
    {
        if (!short.TryParse(OcbText, out short ocb))
        {
            _messageService.ShowError(_localizationService["InvalidOcbMessage"]);
            return;
        }

        byte codeBits = 0;
        if (Bit1) codeBits |= 1 << 0;
        if (Bit2) codeBits |= 1 << 1;
        if (Bit3) codeBits |= 1 << 2;
        if (Bit4) codeBits |= 1 << 3;
        if (Bit5) codeBits |= 1 << 4;

        _moveable.CodeBits = codeBits;
        _moveable.Invisible = Invisible;
        _moveable.ClearBody = ClearBody;
        _moveable.Ocb = ocb;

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
        if (DialogResult is not true && _moveable.Color != _originalColor)
            _colors.Apply(_moveable, _originalColor);
    }

    private static Vector3 ColorToVector3(Color color)
        => new(color.R / 255.0f, color.G / 255.0f, color.B / 255.0f);
}
