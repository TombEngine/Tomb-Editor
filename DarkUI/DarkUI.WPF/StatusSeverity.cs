using DarkUI.WPF.CustomControls;

namespace DarkUI.WPF;

/// <summary>
/// How a control reports its state to the user: the one scale of <see cref="Status.Severity"/> and <see cref="InfoBar.Severity"/>. It chooses the
/// <c>Brush_Status_*</c> brushes that a template draws with.
/// </summary>
public enum StatusSeverity
{
    /// <summary>Nothing is reported; the control draws its normal look. An <see cref="InfoBar"/> draws it as <see cref="Information"/>.</summary>
    None,

    /// <summary>A hint: something the user may want to know, and nothing is wrong.</summary>
    Information,

    /// <summary>The input or the item is valid, or the action worked.</summary>
    Success,

    /// <summary>Something that needs the user, or may cost something.</summary>
    Warning,

    /// <summary>Something that is wrong or did not work.</summary>
    Error
}
