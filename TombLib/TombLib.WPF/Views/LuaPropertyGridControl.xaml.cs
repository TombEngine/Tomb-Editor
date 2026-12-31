#nullable enable

using DarkUI.WPF.Converters;
using DarkUI.WPF.CustomControls;
using System;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.ViewModels;

namespace TombLib.WPF.Views;

public partial class LuaPropertyGridControl : UserControl
{
    private readonly IColorPickerService _colorPicker;

    public LuaPropertyGridControl() : this(new ColorPickerService())
    {
    }

    public LuaPropertyGridControl(IColorPickerService colorPicker)
    {
        _colorPicker = colorPicker;
        Resources.Add("BoolToVisConverter", new BooleanToVisibilityConverter());
        Resources.Add("StringEmptyToVisConverter", new TextToVisibilityConverter());
        Resources.Add("BoolToOpacityConverter", new BoolToDoubleConverter { FalseValue = 0.4 });
        InitializeComponent();
    }

    public LuaPropertyGridViewModel? ViewModel
    {
        get => DataContext as LuaPropertyGridViewModel;
        set => DataContext = value;
    }

    private void ColorPicker_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ColorPickerButton button || button.DataContext is not LuaPropertyRowViewModel row)
            return;

        if (ViewModel is { } viewModel)
            viewModel.Edit(row, () => PickColor(row));
        else
            PickColor(row);
    }

    private void PickColor(LuaPropertyRowViewModel row)
    {
        var initialColor = new Vector3(row.ColorR, row.ColorG, row.ColorB) / 255.0f;
        var result = _colorPicker.PickColor(initialColor, color => SetColor(row, color));
        SetColor(row, result ?? initialColor);
    }

    private static void SetColor(LuaPropertyRowViewModel row, Vector3 color)
    {
        row.ColorR = (byte)Math.Clamp((int)Math.Round(color.X * 255.0f), 0, 255);
        row.ColorG = (byte)Math.Clamp((int)Math.Round(color.Y * 255.0f), 0, 255);
        row.ColorB = (byte)Math.Clamp((int)Math.Round(color.Z * 255.0f), 0, 255);
    }

    private void PropertyName_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2 && sender is FrameworkElement element && element.DataContext is LuaPropertyRowViewModel row)
        {
            row.ResetToDefault();
            e.Handled = true;
        }
    }
}
