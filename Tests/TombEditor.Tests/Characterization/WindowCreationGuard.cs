using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// Refuses every window that the current thread tries to create, so a command that opens a dialog or a message box can never show a real window in a test:
/// the creation fails (WPF and WinForms throw), and the guard records the window class. Windows that only receive messages are allowed, as the
/// dispatcher needs them.
/// </summary>
/// <remarks>
/// The guard is a thread local <c>WH_CBT</c> hook, so it covers the thread that created it and nothing else.
/// </remarks>
internal sealed class WindowCreationGuard : IDisposable
{
    private const int HookCbt = 5;
    private const int CreateWindowCode = 3;
    private static readonly IntPtr s_messageOnlyParent = new(-3);

    private readonly HookProcedure _procedure;
    private readonly List<string> _refused = [];
    private IntPtr _hook;

    /// <summary>Creates a guard for the current thread.</summary>
    public WindowCreationGuard()
    {
        _procedure = Hook;
        _hook = SetWindowsHookEx(HookCbt, _procedure, IntPtr.Zero, GetCurrentThreadId());

        if (_hook == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    private delegate IntPtr HookProcedure(int code, IntPtr wParam, IntPtr lParam);

    /// <summary>Gets the windows that were refused: the class name and the title of each.</summary>
    public IReadOnlyList<string> Refused => _refused;

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }

    private IntPtr Hook(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code == CreateWindowCode)
        {
            try
            {
                var createWindow = Marshal.PtrToStructure<CbtCreateWindow>(lParam);
                var create = Marshal.PtrToStructure<CreateStruct>(createWindow.CreateStruct);

                if (!IsMessageOnlyParent(create.Parent))
                {
                    string title = create.Name == IntPtr.Zero ? string.Empty : Marshal.PtrToStringUni(create.Name) ?? string.Empty;

                    // The class name of a WPF window holds the name of the process and a GUID; neither is part of what the window is.
                    _refused.Add("window " + Regex.Replace(DescribeClass(create.ClassName), @"\[.*\]", "[...]") + " '" + title + "'");
                    return 1;
                }
            }
            catch (Exception exception) when (exception is ArgumentException or MarshalDirectiveException)
            {
                // A window that cannot be described is refused all the same.
                _refused.Add("(unreadable window)");
                return 1;
            }
        }

        return CallNextHookEx(_hook, code, wParam, lParam);
    }

    // The system passes the root of the message-only windows (class "Message") for HWND_MESSAGE.
    private static bool IsMessageOnlyParent(IntPtr parent)
    {
        if (parent == s_messageOnlyParent)
            return true;

        if (parent == IntPtr.Zero)
            return false;

        var name = new StringBuilder(64);

        return GetClassName(parent, name, name.Capacity) > 0 && name.ToString() == "Message";
    }

    private static string DescribeClass(IntPtr className)
        => ((long)className >> 16) == 0 ? "#atom" + (long)className : Marshal.PtrToStringUni(className) ?? "(unnamed)";

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "SetWindowsHookExW")]
    private static extern IntPtr SetWindowsHookEx(int hookType, HookProcedure procedure, IntPtr module, uint threadId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder className, int maxCount);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [StructLayout(LayoutKind.Sequential)]
    private struct CbtCreateWindow
    {
        public IntPtr CreateStruct;
        public IntPtr InsertAfter;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CreateStruct
    {
        public IntPtr CreateParams;
        public IntPtr Instance;
        public IntPtr Menu;
        public IntPtr Parent;
        public int Height;
        public int Width;
        public int Y;
        public int X;
        public int Style;
        public IntPtr Name;
        public IntPtr ClassName;
        public uint ExtendedStyle;
    }
}
