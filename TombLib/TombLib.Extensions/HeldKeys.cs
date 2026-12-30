using System;

namespace TombLib.Extensions;

/// <summary>
/// The modifier keys that the user held, for example for a click on a command or while the mouse moved.
/// </summary>
[Flags]
public enum HeldKeys
{
    /// <summary>None of them.</summary>
    None = 0,

    /// <summary>A Shift key.</summary>
    Shift = 1,

    /// <summary>A Ctrl key.</summary>
    Control = 2,

    /// <summary>An Alt key.</summary>
    Alt = 4
}
