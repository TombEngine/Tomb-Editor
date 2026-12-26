namespace DarkUI.WPF.AvalonDock;

/// <summary>
/// Where the caption and the resize borders of a window without a frame of the system are, in units of WPF. Pure geometry, so it runs without a window.
/// </summary>
/// <param name="CaptionHeight">The height of the caption below the top resize border.</param>
/// <param name="Left">The width of the left resize border.</param>
/// <param name="Top">The height of the top resize border.</param>
/// <param name="Right">The width of the right resize border.</param>
/// <param name="Bottom">The height of the bottom resize border.</param>
public readonly record struct WindowChromeLayout(double CaptionHeight, double Left, double Top, double Right, double Bottom)
{
    /// <summary>
    /// Finds the part of the window under a pixel.
    /// </summary>
    /// <param name="x">The distance of the pixel from the left edge of the window, in pixels.</param>
    /// <param name="y">The distance of the pixel from the top edge of the window, in pixels.</param>
    /// <param name="width">The width of the window, in pixels.</param>
    /// <param name="height">The height of the window, in pixels.</param>
    /// <param name="scale">The pixels of one unit on the monitor of the window.</param>
    /// <returns>The part under the pixel.</returns>
    public WindowChromeArea HitTest(int x, int y, int width, int height, double scale)
    {
        double left = x / scale;
        double top = y / scale;
        double right = (width - x) / scale;
        double bottom = (height - y) / scale;

        bool isLeft = left < Left;
        bool isRight = !isLeft && right <= Right;

        if (top < Top)
            return isLeft ? WindowChromeArea.TopLeft : isRight ? WindowChromeArea.TopRight : WindowChromeArea.Top;

        // The caption ends at the side borders, which resize the window along their whole height.
        bool isCaption = top < Top + CaptionHeight;

        if (!isCaption && bottom <= Bottom)
            return isLeft ? WindowChromeArea.BottomLeft : isRight ? WindowChromeArea.BottomRight : WindowChromeArea.Bottom;

        if (isLeft)
            return WindowChromeArea.Left;

        if (isRight)
            return WindowChromeArea.Right;

        return isCaption ? WindowChromeArea.Caption : WindowChromeArea.Client;
    }
}
