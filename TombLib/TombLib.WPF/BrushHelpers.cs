using System;
using System.Numerics;
using System.Windows.Media;

namespace TombLib.WPF;

public static class BrushHelpers
{
	public static SolidColorBrush CreateFrozenBrush(Color color)
	{
		var brush = new SolidColorBrush(color);
		brush.Freeze();
		return brush;
	}

	public static SolidColorBrush CreateFrozenBrush(string colorValue)
	{
		if (string.IsNullOrWhiteSpace(colorValue))
			throw new ArgumentException("Color value must not be empty.", nameof(colorValue));

		object converted = ColorConverter.ConvertFromString(colorValue);

		if (converted is not Color color)
			throw new ArgumentException($"'{colorValue}' is not a valid color.", nameof(colorValue));

		var brush = new SolidColorBrush(color);
		brush.Freeze();
		return brush;
	}

	public static Pen CreateFrozenPen(Brush brush, double thickness)
	{
		var pen = new Pen(brush, thickness);
		pen.Freeze();
		return pen;
	}

	public static Pen CreateFrozenPen(Color color, double thickness)
	{
		return CreateFrozenPen(CreateFrozenBrush(color), thickness);
	}

	public static Color ToWPFColor(this Vector3 color) => Color.FromRgb((byte)(color.X * 255.0f), (byte)(color.Y * 255.0f), (byte)(color.Z * 255.0f));
	public static Color ToWPFColor(this Vector4 color) => Color.FromArgb((byte)(color.W * 255.0f), (byte)(color.X * 255.0f), (byte)(color.Y * 255.0f), (byte)(color.Z * 255.0f));

	/// <summary>
	/// Converts a color with channels from 0 to 1 to a WPF color, clamping each channel to the byte range instead of wrapping it. Unlike <see cref="ToWPFColor(Vector3)"/>, a channel above 1 gives 255.
	/// </summary>
	public static Color ToClampedWPFColor(this Vector3 color)
	{
		byte r = (byte)Math.Clamp(color.X * 255.0f, 0.0f, 255.0f);
		byte g = (byte)Math.Clamp(color.Y * 255.0f, 0.0f, 255.0f);
		byte b = (byte)Math.Clamp(color.Z * 255.0f, 0.0f, 255.0f);

		return Color.FromRgb(r, g, b);
	}

	public static Brush ToWPFBrush(this Vector3 color) => new Vector4(color, 1.0f).ToWPFBrush();
	public static Vector3 ToFloat3Color(this Color color) => new Vector3(color.R, color.G, color.B) / 255.0f;
	public static Vector4 ToFloat4Color(this Color color) => new Vector4(color.R, color.G, color.B, color.A) / 255.0f;

	public static Brush ToWPFBrush(this Vector4 color, float? alpha = null)
	{
		var brushColor = Color.FromArgb(
			(byte)Math.Max(0, Math.Min(255, Math.Round((alpha.HasValue ? Math.Clamp(alpha.Value, 0.0, 1.0) : color.W) * 255.0f))),
			(byte)Math.Max(0, Math.Min(255, Math.Round(color.X * 255.0f))),
			(byte)Math.Max(0, Math.Min(255, Math.Round(color.Y * 255.0f))),
			(byte)Math.Max(0, Math.Min(255, Math.Round(color.Z * 255.0f))));

		return CreateFrozenBrush(brushColor);
	}

	public static Brush ToWPFBrush(this Vector3 color, float alpha)
	{
		return ToWPFBrush(new Vector4(color.X, color.Y, color.Z, alpha));
	}

	public static float GetBrightness(this Brush b)
	{
		if (b is SolidColorBrush scb)
		{
			Color c = scb.Color;
			return System.Drawing.Color.FromArgb(c.A, c.R, c.G, c.B).GetBrightness();
		}
		else
		{
			return 1.0f;
		}
	}
}
