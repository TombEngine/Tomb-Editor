using System;
using System.Windows.Media;

namespace DarkUI.WPF.Theming.VsCode;

/// <summary>
/// A port of the Color, RGBA and HSLA classes of VS Code (src/vs/base/common/color.ts), including its truncation and rounding rules, so
/// that the derived colours are the same ones VS Code computes.
/// </summary>
internal sealed class VsCodeColor
{
    private HslaValue? _hsla;

    public int R { get; }
    public int G { get; }
    public int B { get; }

    /// <summary>The alpha in [0, 1], rounded to three decimals like RGBA.a.</summary>
    public double A { get; }

    public static VsCodeColor Transparent { get; } = new(0, 0, 0, 0.0);

    // RGBA constructor: channels are clamped, then truncated by "| 0"; alpha is clamped and rounded to 3 decimals.
    public VsCodeColor(double r, double g, double b, double a)
    {
        R = ClampChannel(r);
        G = ClampChannel(g);
        B = ClampChannel(b);
        A = RoundFloat(Math.Max(Math.Min(1.0, a), 0.0), 3);
    }

    // new Color(HSLA): the HSLA is kept as given, the RGBA is derived from it.
    private VsCodeColor(HslaValue hsla)
    {
        _hsla = hsla;

        double h = hsla.H / 360.0;
        double s = hsla.S;
        double l = hsla.L;
        double r, g, b;

        if (s == 0.0)
        {
            r = g = b = l;
        }
        else
        {
            double q = l < 0.5 ? l * (1.0 + s) : l + s - l * s;
            double p = 2.0 * l - q;
            r = HueToRgb(p, q, h + 1.0 / 3.0);
            g = HueToRgb(p, q, h);
            b = HueToRgb(p, q, h - 1.0 / 3.0);
        }

        R = ClampChannel(RoundHalfUp(r * 255.0));
        G = ClampChannel(RoundHalfUp(g * 255.0));
        B = ClampChannel(RoundHalfUp(b * 255.0));
        A = hsla.A;
    }

    public static VsCodeColor FromColor(Color color)
        => new(color.R, color.G, color.B, color.A / 255.0);

    public Color ToColor()
        => Color.FromArgb((byte)ClampChannel(RoundHalfUp(A * 255.0)), (byte)R, (byte)G, (byte)B);

    private HslaValue Hsla => _hsla ??= HslaValue.FromRgba(this);

    // Color.getRelativeLuminance (WCAG 2.0).
    public double GetRelativeLuminance()
    {
        double luminance = 0.2126 * LuminanceOfComponent(R) + 0.7152 * LuminanceOfComponent(G) + 0.0722 * LuminanceOfComponent(B);
        return RoundFloat(luminance, 4);
    }

    public bool IsLighterThan(VsCodeColor other)
        => GetRelativeLuminance() > other.GetRelativeLuminance();

    public bool IsDarkerThan(VsCodeColor other)
        => GetRelativeLuminance() < other.GetRelativeLuminance();

    public VsCodeColor Lighten(double factor)
        => new(new HslaValue(Hsla.H, Hsla.S, Hsla.L + Hsla.L * factor, Hsla.A));

    public VsCodeColor Darken(double factor)
        => new(new HslaValue(Hsla.H, Hsla.S, Hsla.L - Hsla.L * factor, Hsla.A));

    public VsCodeColor MultiplyAlpha(double factor)
        => new(R, G, B, A * factor);

    public VsCodeColor WithOpacity(double opacity)
        => new(R, G, B, opacity);

    // Color.mix: per channel interpolation, factor clamped to [0, 1].
    public VsCodeColor Mix(VsCodeColor other, double factor)
    {
        double normalize = Math.Min(Math.Max(factor, 0.0), 1.0);

        return new VsCodeColor(
            R + (other.R - R) * normalize,
            G + (other.G - G) * normalize,
            B + (other.B - B) * normalize,
            A + (other.A - A) * normalize);
    }

    // Color.makeOpaque: only a non-opaque colour over an opaque background changes.
    public VsCodeColor MakeOpaque(VsCodeColor opaqueBackground)
    {
        if (A == 1.0 || opaqueBackground.A != 1.0)
            return this;

        return new VsCodeColor(
            opaqueBackground.R - A * (opaqueBackground.R - R),
            opaqueBackground.G - A * (opaqueBackground.G - G),
            opaqueBackground.B - A * (opaqueBackground.B - B),
            1.0);
    }

    // Color.getLighterColor ("factor ? factor : 0.5": zero counts as unset).
    public static VsCodeColor GetLighterColor(VsCodeColor of, VsCodeColor relative, double factor)
    {
        if (of.IsLighterThan(relative))
            return of;

        factor = factor != 0.0 ? factor : 0.5;

        double lum1 = of.GetRelativeLuminance();
        double lum2 = relative.GetRelativeLuminance();

        return of.Lighten(factor * (lum2 - lum1) / lum2);
    }

    // Color.getDarkerColor.
    public static VsCodeColor GetDarkerColor(VsCodeColor of, VsCodeColor relative, double factor)
    {
        if (of.IsDarkerThan(relative))
            return of;

        factor = factor != 0.0 ? factor : 0.5;

        double lum1 = of.GetRelativeLuminance();
        double lum2 = relative.GetRelativeLuminance();

        return of.Darken(factor * (lum1 - lum2) / lum1);
    }

    private static double LuminanceOfComponent(int channel)
    {
        double c = channel / 255.0;
        return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    private static double HueToRgb(double p, double q, double t)
    {
        if (t < 0.0)
            t += 1.0;

        if (t > 1.0)
            t -= 1.0;

        if (t < 1.0 / 6.0)
            return p + (q - p) * 6.0 * t;

        if (t < 1.0 / 2.0)
            return q;

        if (t < 2.0 / 3.0)
            return p + (q - p) * (2.0 / 3.0 - t) * 6.0;

        return p;
    }

    // JavaScript's Math.round rounds halves towards positive infinity, unlike Math.Round.
    private static double RoundHalfUp(double value)
        => Math.Floor(value + 0.5);

    private static double RoundFloat(double value, int decimalPoints)
    {
        double decimalFactor = Math.Pow(10.0, decimalPoints);
        return RoundHalfUp(value * decimalFactor) / decimalFactor;
    }

    // min(255, max(0, x)) | 0: truncation, with NaN becoming 0 as in JavaScript.
    private static int ClampChannel(double value)
        => double.IsNaN(value) ? 0 : (int)Math.Min(255.0, Math.Max(0.0, value));

    private sealed class HslaValue
    {
        public int H { get; }
        public double S { get; }
        public double L { get; }
        public double A { get; }

        // HSLA constructor: hue truncated, the other parts rounded to 3 decimals.
        public HslaValue(double h, double s, double l, double a)
        {
            double clampedHue = Math.Max(Math.Min(360.0, h), 0.0);
            H = double.IsNaN(clampedHue) ? 0 : (int)clampedHue;
            S = RoundFloat(Math.Max(Math.Min(1.0, s), 0.0), 3);
            L = RoundFloat(Math.Max(Math.Min(1.0, l), 0.0), 3);
            A = RoundFloat(Math.Max(Math.Min(1.0, a), 0.0), 3);
        }

        public static HslaValue FromRgba(VsCodeColor rgba)
        {
            double r = rgba.R / 255.0;
            double g = rgba.G / 255.0;
            double b = rgba.B / 255.0;

            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            double h = 0.0;
            double s = 0.0;
            double l = (min + max) / 2.0;
            double chroma = max - min;

            if (chroma > 0.0)
            {
                s = Math.Min(l <= 0.5 ? chroma / (2.0 * l) : chroma / (2.0 - 2.0 * l), 1.0);

                if (max == r)
                    h = (g - b) / chroma + (g < b ? 6.0 : 0.0);
                else if (max == g)
                    h = (b - r) / chroma + 2.0;
                else
                    h = (r - g) / chroma + 4.0;

                h *= 60.0;
                h = RoundHalfUp(h);
            }

            return new HslaValue(h, s, l, rgba.A);
        }
    }
}
