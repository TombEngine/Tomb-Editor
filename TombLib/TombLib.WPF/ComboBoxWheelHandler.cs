#nullable enable

using DarkUI.WPF.Extensions;
using System.Windows;

namespace TombLib.WPF;

/// <summary>
/// The old home of the combo box wheel behaviour, kept so that the code that compiles against it still does. The behaviour is
/// <see cref="ComboBoxWheel"/> of DarkUI.WPF, which the DarkUI combo box styles turn on, and this class only forwards to it.
/// </summary>
public static class ComboBoxWheelHandler
{
    /// <summary>Set to false on a combo box that must not react to the wheel on hover. It writes <see cref="ComboBoxWheel.IsEnabledProperty"/> of the same element.</summary>
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(ComboBoxWheelHandler), new PropertyMetadata(true, OnIsEnabledChanged));

    public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);

    /// <summary>Does nothing: the DarkUI styles of the combo boxes switch the wheel behaviour on. Kept so that existing callers compile; the next phase removes it.</summary>
    public static void Install()
    {
    }

    private static void OnIsEnabledChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        => ComboBoxWheel.SetIsEnabled(sender, (bool)e.NewValue);
}
