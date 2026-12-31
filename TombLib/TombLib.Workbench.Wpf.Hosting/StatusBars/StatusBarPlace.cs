namespace TombLib.Workbench.Wpf.StatusBars;

/// <summary>
/// Where a part of a status bar stands in a <see cref="StatusBarPanel"/>.
/// </summary>
public enum StatusBarPlace
{
    /// <summary>From the left edge on, one after the other. Parts without a place of their own stand here.</summary>
    Left,

    /// <summary>In the middle of the bar while that is free.</summary>
    Center,

    /// <summary>At the right, as a part that gives way to the ones of the program.</summary>
    Items,

    /// <summary>From the right edge on: the first one is the furthest right.</summary>
    Right
}
