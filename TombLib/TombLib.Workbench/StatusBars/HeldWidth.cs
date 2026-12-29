using System;

namespace TombLib.Workbench.StatusBars;

/// <summary>
/// The width that a changing text keeps in a status bar. It grows with the text and stays when the text gets shorter, so what stands beside it does not move to and fro with every number.
/// </summary>
public sealed class HeldWidth
{
    private double _needed;

    /// <summary>Gets the width that the text has.</summary>
    public double Width { get; private set; }

    /// <summary>Gets whether the text needs less than it has.</summary>
    public bool IsHeld => Width > _needed;

    /// <summary>
    /// Takes the width of the text as it is now.
    /// </summary>
    /// <param name="needed">The width.</param>
    /// <returns><see cref="Width"/>.</returns>
    public double Hold(double needed)
    {
        _needed = needed;
        Width = Math.Max(Width, needed);

        return Width;
    }

    /// <summary>Gives back what the text does not need.</summary>
    public void Release()
        => Width = _needed;
}
