#nullable enable

namespace TombLib.Imaging;

/// <summary>The filters of <see cref="ImageResampler"/>.</summary>
public enum ResampleFilter
{
    /// <summary>Averages the source pixels whose centers a pixel of the result covers. Enlarging repeats pixels.</summary>
    Box,

    /// <summary>Weights four source pixels on each axis, more when it shrinks, with a cubic curve that keeps edges sharp.</summary>
    Bicubic
}
