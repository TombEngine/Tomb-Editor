using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// Reports mouse buttons and the wheel to WPF as its input of a window does, so WPF finds the element below the point, knows the position and counts the clicks.
/// </summary>
/// <remarks>
/// Messages sent to the window are not enough: WPF drops them while the window is not the one below the pointer. The report has no public constructor, so the helper calls the internal one.
/// WPF asks the system for the pointer when the capture changes, so the pointer is at the point during the click and then goes back to its place.
/// </remarks>
internal static class WindowMouse
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    private const int LeftButton = 1;
    private const int RightButton = 2;

    private static readonly Assembly s_core = typeof(InputManager).Assembly;
    private static readonly Type s_actions = FindType("System.Windows.Input.RawMouseActions");

    /// <summary>Presses and releases a mouse button.</summary>
    /// <param name="element">The element, in a window that is shown.</param>
    /// <param name="point">The point on the element.</param>
    /// <param name="right"><see langword="true"/> for the right button instead of the left one.</param>
    public static void Click(Visual element, Point point, bool right = false)
    {
        PresentationSource source = PresentationSource.FromVisual(element);
        Point client = source.CompositionTarget.TransformToDevice.Transform(element.TransformToAncestor(source.RootVisual).Transform(point));

        int button = right ? RightButton : LeftButton;
        Point screen = element.PointToScreen(point);

        GetCursorPos(out ScreenPoint previous);
        SetCursorPos((int)screen.X, (int)screen.Y);

        // An element that drags asks for the state of the button, which is of the calling thread only.
        SetButton(button, isDown: true);

        try
        {
            Report(source, client, right ? "Activate, AbsoluteMove, Button2Press" : "Activate, AbsoluteMove, Button1Press");
            SetButton(button, isDown: false);
            Report(source, client, right ? "Button2Release" : "Button1Release");
        }
        finally
        {
            SetButton(button, isDown: false);
            SetCursorPos(previous.X, previous.Y);
        }
    }

    /// <summary>Presses the left mouse button on a point, moves the mouse to another point and releases the button there.</summary>
    /// <param name="element">The element, in a window that is shown.</param>
    /// <param name="from">The point on the element where the button is pressed.</param>
    /// <param name="to">The point on the element where the button is released.</param>
    public static void Drag(Visual element, Point from, Point to)
    {
        PresentationSource source = PresentationSource.FromVisual(element);

        Point ToClient(Point point)
            => source.CompositionTarget.TransformToDevice.Transform(element.TransformToAncestor(source.RootVisual).Transform(point));

        void MovePointer(Point point)
        {
            Point screen = element.PointToScreen(point);
            SetCursorPos((int)screen.X, (int)screen.Y);
        }

        GetCursorPos(out ScreenPoint previous);
        MovePointer(from);
        SetButton(LeftButton, isDown: true);

        try
        {
            Report(source, ToClient(from), "Activate, AbsoluteMove, Button1Press");
            MovePointer(to);
            Report(source, ToClient(to), "AbsoluteMove");
            SetButton(LeftButton, isDown: false);
            Report(source, ToClient(to), "Button1Release");
        }
        finally
        {
            SetButton(LeftButton, isDown: false);
            SetCursorPos(previous.X, previous.Y);
        }
    }

    /// <summary>Moves the mouse to a point and turns the wheel there.</summary>
    /// <param name="element">The element, in a window that is shown.</param>
    /// <param name="point">The point on the element.</param>
    /// <param name="delta">The turn: 120 is one notch up, -120 one notch down.</param>
    public static void Wheel(Visual element, Point point, int delta)
    {
        PresentationSource source = PresentationSource.FromVisual(element);
        Point client = source.CompositionTarget.TransformToDevice.Transform(element.TransformToAncestor(source.RootVisual).Transform(point));
        Point screen = element.PointToScreen(point);

        GetCursorPos(out ScreenPoint previous);
        SetCursorPos((int)screen.X, (int)screen.Y);

        try
        {
            Report(source, client, "Activate, AbsoluteMove");
            Report(source, client, "VerticalWheelRotate", delta);
        }
        finally
        {
            SetCursorPos(previous.X, previous.Y);
        }
    }

    /// <summary>Does something while the pointer of the system is at a place, and moves it back.</summary>
    /// <param name="screen">The place, in pixels of the screen.</param>
    /// <param name="action">What to do. It gets the place where the pointer really is, because the system can leave it where it was.</param>
    public static void WhileAt(Point screen, Action<Point> action)
    {
        GetCursorPos(out ScreenPoint previous);
        SetCursorPos((int)screen.X, (int)screen.Y);
        GetCursorPos(out ScreenPoint actual);

        try
        {
            action(new Point(actual.X, actual.Y));
        }
        finally
        {
            SetCursorPos(previous.X, previous.Y);
        }
    }

    private static void SetButton(int button, bool isDown)
    {
        byte[] state = new byte[256];

        GetKeyboardState(state);
        state[button] = isDown ? (byte)0x80 : (byte)0;
        SetKeyboardState(state);
    }

    private static void Report(PresentationSource source, Point client, string actions, int wheel = 0)
    {
        object report = Create("System.Windows.Input.RawMouseInputReport", InputMode.Foreground, Environment.TickCount, source,
            Enum.Parse(s_actions, actions), (int)client.X, (int)client.Y, wheel, nint.Zero);

        var args = (InputEventArgs)Create("System.Windows.Input.InputReportEventArgs", null, report);
        args.RoutedEvent = (RoutedEvent)(typeof(InputManager).GetField("PreviewInputReportEvent", Any)?.GetValue(null)
            ?? throw new MissingFieldException(nameof(InputManager), "PreviewInputReportEvent"));

        InputManager.Current.ProcessInput(args);
    }

    private static object Create(string type, params object?[] arguments)
        => Activator.CreateInstance(FindType(type), Any, null, arguments, null) ?? throw new MissingMethodException(type, ".ctor");

    private static Type FindType(string name)
        => s_core.GetType(name) ?? throw new TypeLoadException(name);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out ScreenPoint point);

    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    private static extern bool GetKeyboardState(byte[] state);

    [DllImport("user32.dll")]
    private static extern bool SetKeyboardState(byte[] state);

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenPoint
    {
        public int X;
        public int Y;
    }
}
