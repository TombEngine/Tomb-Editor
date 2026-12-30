using System.Diagnostics.CodeAnalysis;

namespace TombLib.Extensions.Wpf;

/// <summary>
/// A side of the main window. A later version can add some.
/// </summary>
[Experimental(ExperimentalTypes.Panels)]
public enum PanelSide
{
    /// <summary>The left side.</summary>
    Left,

    /// <summary>The right side.</summary>
    Right,

    /// <summary>The bottom.</summary>
    Bottom
}
