#nullable enable

using Nickelony.Toolkit.ColorSpaces;
using System;
using System.Linq;
using System.Numerics;
using TombLib.Rendering;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Features.ColorPicker;
using TombLib.WPF.Services.Abstract;

namespace TombLib.WPF.Services;

/// <summary>Shows the shared WPF color picker and preserves custom color slots in the editor color scheme.</summary>
public class ColorPickerService : IColorPickerService
{
    // The number of custom slots of a color scheme, and of the picker when there is no scheme.
    private const int SlotCount = 16;

    private readonly Func<ColorScheme?>? _colorSchemeProvider;
    private readonly Action<ColorScheme>? _customColorsChosen;
    private readonly DialogPlacement? _placement;

    /// <param name="colorSchemeProvider">Provides the color scheme whose custom slots are read and persisted on confirmation.</param>
    /// <param name="customColorsChosen">Keeps the custom slots of the scheme after a confirmation copied them into it, or <see langword="null"/> when the scheme
    /// itself is where they are kept.</param>
    /// <param name="placements">Where the position of the picker is kept, or <see langword="null"/> to open it over its owner every time.</param>
    public ColorPickerService(Func<ColorScheme?>? colorSchemeProvider = null, Action<ColorScheme>? customColorsChosen = null, IWindowPlacementStore? placements = null)
    {
        _placement = placements is null ? null : new DialogPlacement(placements, "ColorPicker");
        _colorSchemeProvider = colorSchemeProvider;
        _customColorsChosen = customColorsChosen;
    }

    public Vector3? PickColor(Vector3 initialColor, Action<Vector3>? onColorChanged = null)
    {
        var scheme = _colorSchemeProvider?.Invoke();
        var slots = scheme?.CustomColors.Select(ToSlot) ?? Enumerable.Repeat<ArgbColor?>(null, SlotCount);
        var viewModel = new ColorPickerViewModel(ToColor(initialColor), slots);

        viewModel.PropertyChanged += (_, e) => {
            if (e.PropertyName == nameof(ColorPickerViewModel.SelectedColor))
                onColorChanged?.Invoke(ToVector(viewModel.SelectedColor));
        };

        if (!DialogHost.Show(viewModel, placement: _placement))
        {
            onColorChanged?.Invoke(initialColor);
            return null;
        }

        if (scheme is not null)
        {
            for (int i = 0; i < scheme.CustomColors.Length && i < viewModel.CustomColors.Slots.Count; i++)
                scheme.CustomColors[i] = ToVector4(viewModel.CustomColors.Slots[i]);

            _customColorsChosen?.Invoke(scheme);
        }

        return ToVector(viewModel.SelectedColor);
    }

    // A slot that holds no color is stored as an all-zero vector, which is also what a new color scheme holds.
    private static ArgbColor? ToSlot(Vector4 slot)
        => slot.W > 0.0f ? ToColor(new Vector3(slot.X, slot.Y, slot.Z)) : null;

    private static Vector4 ToVector4(ArgbColor? slot)
        => slot is { } color ? new Vector4(ToVector(color), 1.0f) : Vector4.Zero;

    private static ArgbColor ToColor(Vector3 color)
        => ArgbColor.FromRgb(ToChannel(color.X), ToChannel(color.Y), ToChannel(color.Z));

    private static byte ToChannel(float value)
        => (byte)Math.Clamp((int)Math.Round(value * 255.0f), 0, 255);

    private static Vector3 ToVector(ArgbColor color)
        => new Vector3(color.R, color.G, color.B) / 255.0f;
}
