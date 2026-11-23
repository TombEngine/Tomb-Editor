using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Rendering;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// Renders the text view of an editor to pixels and compares two renderings, so a test can say that a squiggle, a fade or a
/// highlight was drawn under a range of the text and nowhere else. The view must be shown in a window.
/// </summary>
internal sealed class EditorRendering
{
	private EditorRendering(int width, int height, byte[] pixels)
	{
		Width = width;
		Height = height;
		Pixels = pixels;
	}

	public int Width { get; }

	public int Height { get; }

	public byte[] Pixels { get; }

	/// <summary>
	/// Renders the text view of an editor.
	/// </summary>
	/// <param name="editor">The editor, shown in a window.</param>
	/// <returns>The pixels of the text view.</returns>
	public static EditorRendering Capture(TextEditor editor)
	{
		TextView view = editor.TextArea.TextView;

		editor.UpdateLayout();
		view.EnsureVisualLines();

		int width = (int)Math.Ceiling(view.ActualWidth);
		int height = (int)Math.Ceiling(view.ActualHeight);
		RenderTargetBitmap bitmap = new(width, height, 96, 96, PixelFormats.Pbgra32);

		bitmap.Render(view);

		byte[] pixels = new byte[width * height * 4];

		bitmap.CopyPixels(pixels, width * 4, 0);

		return new EditorRendering(width, height, pixels);
	}

	/// <summary>
	/// Gets the bounding box of the pixels that differ from another rendering.
	/// </summary>
	/// <param name="other">The rendering to compare with, of the same size.</param>
	/// <returns>The box, or <see cref="Rect.Empty"/> when the renderings are the same.</returns>
	public Rect GetDifference(EditorRendering other)
	{
		Assert.AreEqual((Width, Height), (other.Width, other.Height), "the renderings must be of the same size");

		int minX = int.MaxValue;
		int minY = int.MaxValue;
		int maxX = -1;
		int maxY = -1;

		for (int y = 0; y < Height; y++)
		{
			for (int x = 0; x < Width; x++)
			{
				int index = ((y * Width) + x) * 4;

				if (Pixels[index] == other.Pixels[index] && Pixels[index + 1] == other.Pixels[index + 1]
					&& Pixels[index + 2] == other.Pixels[index + 2] && Pixels[index + 3] == other.Pixels[index + 3])
				{
					continue;
				}

				minX = Math.Min(minX, x);
				minY = Math.Min(minY, y);
				maxX = Math.Max(maxX, x);
				maxY = Math.Max(maxY, y);
			}
		}

		return maxX < 0 ? Rect.Empty : new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
	}

	/// <summary>
	/// Measures the ink in an area: how far its pixels are from the background, summed. Text that is faded has less ink, and text
	/// with a line through it has more, whatever the subpixel placement of its glyphs does to single pixels.
	/// </summary>
	/// <param name="area">The area, in pixels of the rendering; the part outside the rendering is left out.</param>
	/// <returns>The sum of the distances of the pixels of the area from the background colour, over the three colour channels.</returns>
	public long GetInk(Rect area)
	{
		// The background is the colour of the corner that holds no text.
		int corner = ((Height - 1) * Width * 4) + ((Width - 1) * 4);
		byte[] background = [Pixels[corner], Pixels[corner + 1], Pixels[corner + 2]];
		int left = Math.Max(0, (int)Math.Floor(area.Left));
		int right = Math.Min(Width, (int)Math.Ceiling(area.Right));
		int top = Math.Max(0, (int)Math.Floor(area.Top));
		int bottom = Math.Min(Height, (int)Math.Ceiling(area.Bottom));
		long ink = 0;

		for (int y = top; y < bottom; y++)
		{
			for (int x = left; x < right; x++)
			{
				int index = ((y * Width) + x) * 4;

				for (int channel = 0; channel < 3; channel++)
					ink += Math.Abs(Pixels[index + channel] - background[channel]);
			}
		}

		return ink;
	}

	/// <summary>
	/// Gets the horizontal span of a range of text on its line, in the coordinates of the text view.
	/// </summary>
	/// <param name="editor">The editor, shown in a window.</param>
	/// <param name="offset">The start of the range.</param>
	/// <param name="length">The length of the range, on one line.</param>
	/// <returns>The left and the right edge of the range and the top and bottom of its line.</returns>
	public static Rect GetSpan(TextEditor editor, int offset, int length)
	{
		TextView view = editor.TextArea.TextView;

		view.EnsureVisualLines();

		TextViewPosition start = new(editor.Document.GetLocation(offset));
		TextViewPosition end = new(editor.Document.GetLocation(offset + length));
		Point left = view.GetVisualPosition(start, VisualYPosition.LineTop) - view.ScrollOffset;
		Point right = view.GetVisualPosition(end, VisualYPosition.LineBottom) - view.ScrollOffset;

		return new Rect(left, right);
	}
}
