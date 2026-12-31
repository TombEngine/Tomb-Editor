using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Threading;
using TombEditor.Commands;
using TombEditor.Tests.Surfaces;
using TombLib.WPF.Dialogs;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// Opens the windows of the editor as the user does, with the commands of the menus, over a window that stands for the main window.
/// </summary>
internal sealed class CommandWindows : IDisposable
{
    private readonly SurfaceRig _rig;
    private readonly Window? _previousMainWindow = Application.Current.MainWindow;

    /// <summary>Shows the window that owns the others.</summary>
    /// <param name="rig">The editor.</param>
    public CommandWindows(SurfaceRig rig)
    {
        _rig = rig;
        Owner = new Window { Width = 1200.0, Height = 800.0, Left = 100.0, Top = 60.0, WindowStartupLocation = WindowStartupLocation.Manual };
        Owner.Show();
        Application.Current.MainWindow = Owner;
        SurfaceRig.Pump();
    }

    /// <summary>Gets the window that owns the others.</summary>
    public Window Owner { get; }

    /// <summary>Runs a command that opens a window which stays open, and gives the view of it.</summary>
    /// <param name="command">The name of the command.</param>
    /// <returns>The view.</returns>
    public DialogView Open(string command)
    {
        Run(command);
        SurfaceRig.Pump();

        return OpenViews().Last();
    }

    /// <summary>Runs what opens a modal window, uses the window while it is open and closes it then.</summary>
    /// <param name="open">Opens the window.</param>
    /// <param name="name">What opens it, for the message of a failure.</param>
    /// <param name="use">What happens while the window is open.</param>
    public static void During(Action open, string name, Action<DialogView> use)
    {
        ExceptionDispatchInfo? failure = null;
        bool wasOpen = false;

        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            foreach (DialogView view in OpenViews().TakeLast(1).ToArray())
            {
                wasOpen = true;

                try
                {
                    use(view);
                }
                catch (Exception exception)
                {
                    failure = ExceptionDispatchInfo.Capture(exception);
                }

                Close(view);
            }
        }));

        open();
        SurfaceRig.Pump();
        failure?.Throw();
        Assert.IsTrue(wasOpen, $"{name} opens a window.");
    }

    /// <summary>Runs a command.</summary>
    /// <param name="command">The name of the command.</param>
    public void Run(string command)
    {
        Owner.Activate();

        try
        {
            _rig.Provider.GetRequiredService<InteractiveCommandRunner>().Run(CommandHandler.GetCommand(command));
        }
        catch (CommandUnavailableException)
        {
            // The test closed the window without accepting it.
        }
    }

    /// <summary>Closes the window of a view as its close button does.</summary>
    /// <param name="view">The view.</param>
    public static void Close(DialogView view)
        => Window.GetWindow(view)?.Close();

    /// <summary>Gets the views of the open windows, the last one opened last.</summary>
    /// <returns>The views.</returns>
    public static IReadOnlyList<DialogView> OpenViews()
        => [.. Application.Current.Windows.OfType<Window>().Where(static window => window.IsVisible).SelectMany(static window => ShownView.Find<DialogView>(window))];

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (DialogView view in OpenViews())
            Close(view);

        Application.Current.MainWindow = null;
        Owner.Close();
        SurfaceRig.Pump();
        Application.Current.MainWindow = _previousMainWindow;
    }
}
