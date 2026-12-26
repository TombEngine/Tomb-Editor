using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.ColorPicker;
using Nickelony.Toolkit.ColorSpaces;
using System.Collections.Generic;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombLib.WPF.Features.ColorPicker;

/// <summary>Holds the color that the picker edits and the editable palette of custom color slots, as a working copy until the dialog is accepted.</summary>
public partial class ColorPickerViewModel : DialogViewModel
{
    [ObservableProperty] private ArgbColor _selectedColor;
    [ObservableProperty] private int _selectedSlot = -1;

    /// <summary>Creates a view model that opens on a color.</summary>
    /// <param name="initialColor">The color the picker starts with.</param>
    /// <param name="customColors">The custom slots in order; <see langword="null"/> is an empty slot.</param>
    /// <param name="localization">The localization service for the texts of the picker, or <see langword="null"/> for a new one.</param>
    public ColorPickerViewModel(ArgbColor initialColor, IEnumerable<ArgbColor?> customColors, ILocalizationService? localization = null)
    {
        ILocalizationService texts = (localization ?? new LocalizationService()).WithKeysFor(this);

        _selectedColor = initialColor;

        Labels = CreateLabels(texts);
        CustomColors = new ColorPalette(texts["CustomColors"], customColors, isEditable: true);
        Palettes = [CustomColors];
    }

    /// <summary>Gets the texts of the picker.</summary>
    public ColorPickerLabels Labels { get; }

    /// <summary>
    /// Gets the custom color slots. A slot that the user assigns in the picker (Ctrl and a click) or with <see cref="SaveCustomCommand"/> changes this
    /// working copy; the service that opened the dialog stores it when the dialog is accepted.
    /// </summary>
    public ColorPalette CustomColors { get; }

    /// <summary>Gets the palettes that the picker shows below the recent colors.</summary>
    public IReadOnlyList<ColorPalette> Palettes { get; }

    [RelayCommand]
    private void Accept()
        => RequestClose(true);

    [RelayCommand]
    private void Cancel()
        => RequestClose(false);

    // The color goes to the slot that the user chose last (a click on a swatch sets the color of the picker), then to the first empty slot, then to the first slot.
    [RelayCommand]
    private void SaveCustom()
    {
        if (CustomColors.Slots.Count == 0)
            return;

        int index = SelectedSlot >= 0 ? SelectedSlot : FindEmptySlot();

        CustomColors.SetSlot(index, SelectedColor);
        SelectedSlot = index;
    }

    partial void OnSelectedColorChanged(ArgbColor value)
    {
        // A color that a slot holds makes that slot the selected one; any other color leaves the selection where it was.
        for (int i = 0; i < CustomColors.Slots.Count; i++)
        {
            if (CustomColors.Slots[i] == value)
            {
                SelectedSlot = i;
                return;
            }
        }
    }

    private int FindEmptySlot()
    {
        for (int i = 0; i < CustomColors.Slots.Count; i++)
        {
            if (CustomColors.Slots[i] is null)
                return i;
        }

        return 0;
    }

    private static ColorPickerLabels CreateLabels(ILocalizationService texts)
    {
        return ColorPickerLabels.Default with
        {
            Hex = texts["Hex"],
            Red = texts["Red"],
            Green = texts["Green"],
            Blue = texts["Blue"],
            Alpha = texts["Alpha"],
            RedName = texts["RedName"],
            GreenName = texts["GreenName"],
            BlueName = texts["BlueName"],
            AlphaName = texts["AlphaName"],
            HueName = texts["HueName"],
            Intensity = texts["Intensity"],
            SquareName = texts["SquareName"],
            RecentColors = texts["RecentColors"],
            SwatchGridName = texts["SwatchGridName"],
            EmptySwatchName = texts["EmptySwatchName"],
            Details = texts["Details"],
            Accept = texts["Accept"],
            Cancel = texts["Cancel"]
        };
    }
}
