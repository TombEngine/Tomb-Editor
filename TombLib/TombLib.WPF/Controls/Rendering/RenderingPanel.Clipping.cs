using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TombLib.WPF.Controls.Rendering;

/// <summary>
/// The place of the native window in a panel that scrolls. WPF does not cut a native window off at the edge of a scroll viewer, so the window would lie on the
/// controls next to it. It gets the size of the part that is in view instead.
/// </summary>
public partial class RenderingPanel
{
    // The base class has written the place of the whole element into the message; only the part in view is left of it.
    private void PlaceInView(IntPtr position)
    {
        if (ActualWidth <= 0.0 || ActualHeight <= 0.0)
            return;

        var whole = new Rect(RenderSize);
        Rect part = GetPartInView();

        if (part == whole)
            return;

        NativeWindowPosition place = Marshal.PtrToStructure<NativeWindowPosition>(position);
        double scaleX = place.Width / whole.Width;
        double scaleY = place.Height / whole.Height;

        if (part.IsEmpty)
        {
            place.Width = 0;
            place.Height = 0;
        }
        else
        {
            place.X += (int)Math.Round(part.X * scaleX);
            place.Y += (int)Math.Round(part.Y * scaleY);
            place.Width = (int)Math.Round(part.Width * scaleX);
            place.Height = (int)Math.Round(part.Height * scaleY);
        }

        Marshal.StructureToPtr(place, position, false);
    }

    private Rect GetPartInView()
    {
        var part = new Rect(RenderSize);

        for (DependencyObject? parent = VisualTreeHelper.GetParent(this); parent is not null && !part.IsEmpty; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is ScrollContentPresenter view)
                part.Intersect(view.TransformToDescendant(this).TransformBounds(new Rect(view.RenderSize)));
        }

        return part;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeWindowPosition
    {
        public IntPtr Window;
        public IntPtr InsertAfter;
        public int X;
        public int Y;
        public int Width;
        public int Height;
        public uint Flags;
    }
}
