namespace DarkUI.WPF;

/// <summary>
/// App-wide setting for the mouse wheel on value controls: the DarkUI combo boxes (<see cref="Extensions.ComboBoxWheel"/>) and <see cref="CustomControls.NumericUpDown"/>.
/// </summary>
public static class WheelBehavior
{
    /// <summary>
    /// Gets or sets whether the wheel changes the value of a combo box or a number box only while the control has the keyboard focus, so that the wheel over an unfocused control scrolls the page
    /// behind it. The default is <see langword="true"/>. An app that wants the wheel to act on whatever the pointer is over, as WinForms combo boxes do, sets it to <see langword="false"/> once at
    /// start-up. A control whose own property is set (<c>ComboBoxWheel.RequireFocus</c>, <c>NumericUpDown.RequireFocusForMouseWheel</c>) ignores this value.
    /// </summary>
    public static bool RequireFocus { get; set; } = true;
}
