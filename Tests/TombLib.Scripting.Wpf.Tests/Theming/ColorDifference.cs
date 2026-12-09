namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// How far apart two colors look: the CIEDE2000 difference of two <c>#RRGGBB</c> colors (about 2 is the least that an eye sees side by side, 10 and
/// more is a difference that a reader of code tells at a glance).
/// </summary>
internal static class ColorDifference
{
	/// <summary>
	/// The least difference that counts as "visibly different" for the two kinds of command of a script.
	/// </summary>
	public const double Visible = 10.0;

	/// <summary>
	/// Gets the CIEDE2000 difference of two colors.
	/// </summary>
	/// <param name="first">One color as <c>#RRGGBB</c>.</param>
	/// <param name="second">The other color as <c>#RRGGBB</c>.</param>
	/// <returns>The difference, 0 for the same color.</returns>
	public static double Between(string first, string second)
	{
		(double l1, double a1, double b1) = ToLab(first);
		(double l2, double a2, double b2) = ToLab(second);

		double meanChroma = (Math.Sqrt((a1 * a1) + (b1 * b1)) + Math.Sqrt((a2 * a2) + (b2 * b2))) / 2.0;
		double chromaRoot = Math.Pow(meanChroma, 7.0);
		double g = 0.5 * (1.0 - Math.Sqrt(chromaRoot / (chromaRoot + Math.Pow(25.0, 7.0))));
		double a1Prime = (1.0 + g) * a1;
		double a2Prime = (1.0 + g) * a2;
		double c1 = Math.Sqrt((a1Prime * a1Prime) + (b1 * b1));
		double c2 = Math.Sqrt((a2Prime * a2Prime) + (b2 * b2));
		double h1 = Hue(b1, a1Prime);
		double h2 = Hue(b2, a2Prime);

		double deltaL = l2 - l1;
		double deltaC = c2 - c1;
		double deltaHue = 0.0;

		if (c1 * c2 != 0.0)
		{
			deltaHue = h2 - h1;

			if (deltaHue > 180.0)
				deltaHue -= 360.0;
			else if (deltaHue < -180.0)
				deltaHue += 360.0;
		}

		double deltaH = 2.0 * Math.Sqrt(c1 * c2) * Math.Sin(ToRadians(deltaHue / 2.0));
		double meanL = (l1 + l2) / 2.0;
		double meanC = (c1 + c2) / 2.0;
		double meanHue = h1 + h2;

		if (c1 * c2 != 0.0)
		{
			meanHue = (h1 + h2) / 2.0;

			if (Math.Abs(h1 - h2) > 180.0)
				meanHue += h1 + h2 < 360.0 ? 180.0 : -180.0;
		}

		double t = 1.0
			- (0.17 * Math.Cos(ToRadians(meanHue - 30.0)))
			+ (0.24 * Math.Cos(ToRadians(2.0 * meanHue)))
			+ (0.32 * Math.Cos(ToRadians((3.0 * meanHue) + 6.0)))
			- (0.20 * Math.Cos(ToRadians((4.0 * meanHue) - 63.0)));

		double rotation = 30.0 * Math.Exp(-Math.Pow((meanHue - 275.0) / 25.0, 2.0));
		double meanChromaRoot = Math.Pow(meanC, 7.0);
		double rc = 2.0 * Math.Sqrt(meanChromaRoot / (meanChromaRoot + Math.Pow(25.0, 7.0)));
		double sl = 1.0 + ((0.015 * Math.Pow(meanL - 50.0, 2.0)) / Math.Sqrt(20.0 + Math.Pow(meanL - 50.0, 2.0)));
		double sc = 1.0 + (0.045 * meanC);
		double sh = 1.0 + (0.015 * meanC * t);
		double rt = -Math.Sin(ToRadians(2.0 * rotation)) * rc;

		double lightness = deltaL / sl;
		double chroma = deltaC / sc;
		double hue = deltaH / sh;

		return Math.Sqrt((lightness * lightness) + (chroma * chroma) + (hue * hue) + (rt * chroma * hue));
	}

	private static double Hue(double b, double a)
	{
		if (b == 0.0 && a == 0.0)
			return 0.0;

		double degrees = Math.Atan2(b, a) * 180.0 / Math.PI;

		return degrees < 0.0 ? degrees + 360.0 : degrees;
	}

	private static double ToRadians(double degrees)
		=> degrees * Math.PI / 180.0;

	private static (double L, double A, double B) ToLab(string color)
	{
		double r = Linearize(Convert.ToInt32(color.Substring(1, 2), 16));
		double g = Linearize(Convert.ToInt32(color.Substring(3, 2), 16));
		double b = Linearize(Convert.ToInt32(color.Substring(5, 2), 16));

		double x = ((0.4124564 * r) + (0.3575761 * g) + (0.1804375 * b)) / 0.95047;
		double y = (0.2126729 * r) + (0.7151522 * g) + (0.0721750 * b);
		double z = ((0.0193339 * r) + (0.1191920 * g) + (0.9503041 * b)) / 1.08883;

		double fx = Pivot(x);
		double fy = Pivot(y);
		double fz = Pivot(z);

		return ((116.0 * fy) - 16.0, 500.0 * (fx - fy), 200.0 * (fy - fz));
	}

	private static double Linearize(int channel)
	{
		double value = channel / 255.0;

		return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
	}

	private static double Pivot(double value)
		=> value > 0.008856 ? Math.Cbrt(value) : ((7.787 * value) + (16.0 / 116.0));
}
