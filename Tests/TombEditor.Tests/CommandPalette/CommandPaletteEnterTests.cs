using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Nickelony.Toolkit.Commands;
using TestSupport;
using TombEditor.Features.CommandPalette;
using TombEditor.Tests.KeyBindings;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Palette;
using TombLib.WPF.Controls.Rendering;

namespace TombEditor.Tests.CommandPalette;

/// <summary>
/// The keys of a palette that is open over the 3D view, whose native window keeps the Windows focus. The Enter that runs a command ends with the palette: neither its character message nor its repeats, while it is held, press the default button of the dialog that the command opens.
/// </summary>
[TestClass]
[DoNotParallelize]
public class CommandPaletteEnterTests
{
    private const int VkReturn = 0x0D;

    [TestMethod]
    [DataRow(true, false)]
    [DataRow(true, true)]
    [DataRow(false, false)]
    [DataRow(false, true)]
    public void TheEnterThatOpensADialog_LeavesItOpen_AndTheNextOneConfirmsIt(bool isFrom3DView, bool isHeld)
    {
        StaUiThread.Run(() =>
        {
            var panel = new RenderingPanel();
            var button = new Button { Content = "Panel" };
            var content = new Grid { Children = { panel, button } };
            var window = new Window { Content = content, Width = 700, Height = 500, Left = 0, Top = 0, ShowInTaskbar = false };
            Window? dialog = null;
            bool? result = null;

            using var commands = new CommandHost();
            using var palette = new PaletteHost(commands);
            using var launcher = new CommandPaletteLauncher(palette);

            commands.Register("test",
            [
                CommandDescriptor.CreateWithoutResult("test.dialog", CommandKind.Action, (_, _) =>
                {
                    dialog = CreateDialog(window);
                    result = dialog.ShowDialog();

                    return Task.CompletedTask;
                }).WithTitle("Open the dialog").WithCategory("Test")
            ]);

            window.Show();
            _ = window.Activate();
            launcher.Attach(window, static () => 0.0);

            try
            {
                UiPump.WaitUntil(() => panel.Handle != IntPtr.Zero && window.IsActive, "the active window with its 3D view");
                _ = isFrom3DView ? panel.Focus() : button.Focus();
                UiPump.Flush();

                launcher.Show();
                UiPump.WaitUntil(() => palette.Controller.State.Rows.Any(static row => row.Item is not null) && Keyboard.FocusedElement is TextBox, "the palette with its command");

                IntPtr focused = isFrom3DView ? panel.Handle : new WindowInteropHelper(window).Handle;

                // The command blocks in the dialog, so the keys that follow are pressed from its own message loop.
                bool isOpenAfterTheKey = false;

                _ = window.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, () => WhenOpen(() => dialog, shown =>
                {
                    IntPtr handle = new WindowInteropHelper(shown).Handle;

                    if (isHeld)
                    {
                        for (int repeat = 0; repeat < 3; repeat++)
                            PostedKeys.Post(handle, PostedKeys.WmKeyDown, VkReturn, isRepeat: true);
                    }

                    Pump(200);
                    isOpenAfterTheKey = shown.IsVisible;

                    if (!isOpenAfterTheKey)
                        return;

                    PostedKeys.Post(handle, PostedKeys.WmKeyUp, VkReturn);
                    PostedKeys.Post(handle, PostedKeys.WmKeyDown, VkReturn);
                }));

                PostedKeys.Post(focused, PostedKeys.WmKeyDown, VkReturn);
                UiPump.WaitUntil(() => dialog is { IsVisible: false } && result is not null, "the dialog to be confirmed");

                Assert.IsTrue(isOpenAfterTheKey, "The dialog is still open after the Enter of the palette.");
                Assert.AreEqual(true, result, "Enter confirms the dialog once it is pressed again.");
            }
            finally
            {
                dialog?.Close();
                window.Close();
            }
        });
    }

    [TestMethod]
    public void ALetterTypedInThePaletteOverThe3DView_ArrivesOnce()
    {
        StaUiThread.Run(() =>
        {
            var panel = new RenderingPanel();
            var window = new Window { Content = new Grid { Children = { panel } }, Width = 700, Height = 500, Left = 0, Top = 0, ShowInTaskbar = false };

            using var commands = new CommandHost();
            using var palette = new PaletteHost(commands);
            using var launcher = new CommandPaletteLauncher(palette);

            window.Show();
            _ = window.Activate();
            launcher.Attach(window, static () => 0.0);

            try
            {
                UiPump.WaitUntil(() => panel.Handle != IntPtr.Zero && window.IsActive, "the active window with its 3D view");
                _ = panel.Focus();
                UiPump.Flush();
                launcher.Show();
                UiPump.WaitUntil(static () => Keyboard.FocusedElement is TextBox, "the palette");

                PostedKeys.Post(panel.Handle, PostedKeys.WmKeyDown, 0x58);
                PostedKeys.Post(panel.Handle, PostedKeys.WmKeyUp, 0x58);
                PostedKeys.Post(panel.Handle, PostedKeys.WmKeyDown, 0x59);
                PostedKeys.Post(panel.Handle, PostedKeys.WmKeyUp, 0x59);
                Pump(200);

                Assert.AreEqual(PaletteModes.Commands.Prefix + "xy", (Keyboard.FocusedElement as TextBox)?.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static Window CreateDialog(Window owner)
    {
        var root = new Grid { Focusable = true };
        var ok = new Button { Content = "OK", IsDefault = true };
        var dialog = new Window { Owner = owner, Content = root, Width = 300, Height = 200, ShowInTaskbar = false };

        _ = root.Children.Add(ok);
        ok.Click += (_, _) => dialog.DialogResult = true;
        dialog.Loaded += (_, _) => root.Focus();

        return dialog;
    }

    private static void WhenOpen(Func<Window?> find, Action<Window> body)
    {
        var watch = Stopwatch.StartNew();
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(20.0) };

        timer.Tick += (_, _) =>
        {
            if (watch.ElapsedMilliseconds > 10000)
                timer.Stop();

            if (find() is not { } shown)
                return;

            timer.Stop();
            body(shown);
        };

        timer.Start();
    }

    private static void Pump(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(milliseconds), DispatcherPriority.Background, (_, _) => frame.Continue = false, Dispatcher.CurrentDispatcher);

        Dispatcher.PushFrame(frame);
        timer.Stop();
    }
}
