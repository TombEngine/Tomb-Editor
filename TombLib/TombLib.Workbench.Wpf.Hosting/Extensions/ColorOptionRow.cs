using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Numerics;
using System.Windows.Media;
using TombLib.Extensions;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>The row of an option that is a color.</summary>
/// <param name="option">The option.</param>
public sealed partial class ColorOptionRow(ColorOption option) : ExtensionOptionRow(option)
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Shown))]
    private Vector3 _color;

    /// <summary>Gets or sets what lets the user pick a color.</summary>
    public IColorPickerService ColorPicker { get; set; } = new ColorPickerService();

    /// <summary>Gets the color as the field shows it.</summary>
    public Color Shown => Color.ToClampedWPFColor();

    /// <inheritdoc />
    public override object Value { get => Color; set => Color = (Vector3)value; }

    [RelayCommand]
    private void Pick()
        => Color = ColorPicker.PickColor(Color) ?? Color;
}
