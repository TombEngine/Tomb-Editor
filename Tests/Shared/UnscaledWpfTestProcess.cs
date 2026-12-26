using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace TestSupport;

/// <summary>
/// Makes a WPF test process unaware of the display scale, so it lays out and renders at 96 dpi on a display at 125 or 150 percent as on one at 100 percent:
/// the sizes, the layout rounding and the pixels that the tests pin assume 96 dpi.
/// </summary>
/// <remarks>
/// <para>
/// The test host declares no awareness of its own, and WPF makes the process aware when it starts, unless the process has chosen already. The choice is made
/// once per process, so it is made here, when the test assembly loads and before any test starts WPF. Windows then gives the process 96 dpi and scales its windows
/// as bitmaps. A test that needs the pixels of the desktop sets the awareness of its own thread (see <c>WindowPlacementKit</c>).
/// </para>
/// <para>
/// <c>Tests/Directory.Build.props</c> compiles this file into every test project that uses WPF. <c>TemplatePixelTests.TheHost_RendersAt96Dpi</c> of DarkUI.WPF.Tests
/// fails when the process is scaled after all.
/// </para>
/// </remarks>
internal static class UnscaledWpfTestProcess
{
    // DPI_AWARENESS_CONTEXT_UNAWARE.
    private const nint Unaware = -1;

    [ModuleInitializer]
    internal static void Initialize()
    {
        // The context exists from Windows 10 version 1703. The call fails when the process has chosen already; TheHost_RendersAt96Dpi then reports the scale.
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 15063))
            _ = SetProcessDpiAwarenessContext(Unaware);
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetProcessDpiAwarenessContext(nint context);
}
