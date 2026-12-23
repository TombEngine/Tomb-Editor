using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using TombLib.WPF;

namespace TombLib.Test;

/// <summary>
/// The block of the other windows of the program while a dialog of Windows is open.
/// </summary>
[TestClass]
public class ThreadWindowsBlockTests
{
    [TestMethod]
    public void EveryOtherWindowIsBlockedUntilTheDialogCloses_AndTheOwnerIsLeftToTheDialog()
    {
        StaTest.Run(() =>
        {
            Window main = CreateWindow();
            Window floating = CreateWindow();
            Window blockedBefore = CreateWindow();

            try
            {
                foreach (Window window in new[] { main, floating, blockedBefore })
                    window.Show();

                EnableWindow(HandleOf(blockedBefore), false);

                using (new ThreadWindowsBlock(HandleOf(floating)))
                {
                    Assert.IsFalse(IsWindowEnabled(HandleOf(main)), "A second dialog cannot be opened from the main window.");
                    Assert.IsTrue(IsWindowEnabled(HandleOf(floating)), "The dialog blocks its owner itself.");
                }

                Assert.IsTrue(IsWindowEnabled(HandleOf(main)), "The main window takes input again.");
                Assert.IsFalse(IsWindowEnabled(HandleOf(blockedBefore)), "A window that another dialog blocks stays blocked.");
            }
            finally
            {
                blockedBefore.Close();
                floating.Close();
                main.Close();
            }
        });
    }

    private static Window CreateWindow()
        => new() { Width = 100, Height = 100, WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

    private static IntPtr HandleOf(Window window) => new WindowInteropHelper(window).Handle;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowEnabled(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnableWindow(IntPtr window, [MarshalAs(UnmanagedType.Bool)] bool enable);
}
