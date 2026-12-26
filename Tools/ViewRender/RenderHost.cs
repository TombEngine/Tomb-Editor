using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using DarkUI.WPF;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TombEditor.Composition;
using TombEditor.Sessions;
using TombEditor;
using TombEditor.Settings;
using TombIDE.Hosting;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Services.Abstract;
using TombLib.Theming.Wpf;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace ViewRender;

/// <summary>
/// Starts the WPF application of a host on a thread of its own, the way the real application starts it, and runs the work on that thread. Nothing in it shows a window,
/// reads a real configuration folder or sends input.
/// </summary>
internal static class RenderHost
{
    private static readonly List<string> s_unhandled = [];

    private static ServiceProvider? s_editor;

    private static HostKind s_kind;

    /// <summary>Runs the work on a new STA thread that has the application of the host, and returns what the work threw, if anything.</summary>
    /// <param name="kind">The host to start.</param>
    /// <param name="work">The work, which runs on the UI thread of the application.</param>
    /// <returns>The exception of the work, or <see langword="null"/>.</returns>
    public static Exception? Run(HostKind kind, Action work)
    {
        Exception? failure = null;

        var thread = new Thread(() =>
        {
            try
            {
                // The first DPI that is registered in a process becomes the default of every visual that has none: 96 dpi, whatever the display is set to.
                VisualTreeHelper.SetRootDpi(new DrawingVisual(), new DpiScale(1.0, 1.0));

                s_kind = kind;

                IsolateUserData();
                StartApplication(kind);

                work();

                StudioHost.Shutdown();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            finally
            {
                DeleteScratch();
            }
        })
        {
            Name = "ViewRender " + kind
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        return failure;
    }

    /// <summary>Waits for a task while the dispatcher runs, because the continuations of the shell and of the views need it.</summary>
    /// <param name="task">The task.</param>
    public static void Await(Task task)
    {
        if (!task.IsCompleted)
        {
            var frame = new DispatcherFrame();

            _ = task.ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
            Dispatcher.PushFrame(frame);
        }

        task.GetAwaiter().GetResult();
    }

    /// <summary>Runs the dispatcher down to idle priority, so that bindings, triggers and the layout that they ask for settle as in a real window.</summary>
    public static void Settle()
    {
        var frame = new DispatcherFrame();

        _ = Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => frame.Continue = false);
        Dispatcher.PushFrame(frame);
    }

    /// <summary>Gets the services of the level that the views of Tomb Editor show, or <see langword="null"/> when the host shows the views of another program.</summary>
    public static IServiceProvider? LevelServices
        => s_editor?.GetRequiredService<ILevelSessionHost>().Current?.Services;

    /// <summary>
    /// Gives the views of Tomb Editor new services over the simple level that the tests use, which is all that they read. Every view gets services of its own, so that nothing a view did to
    /// the shared state (the configuration, the level, a timer that it started) reaches the next one.
    /// </summary>
    public static void ResetEditor()
    {
        if (s_kind != HostKind.Suite)
            return;

        if (s_editor is not null)
        {
            // Whatever the last view left on the dispatcher runs against the services it was made for.
            Quiesce();
            s_editor.GetRequiredService<EditorStart>().Stop();
        }

        var services = new ServiceCollection();

        services.AddSingleton(TombEditorSettingsHost.CreateInMemory().Settings);
        services.AddTombEditorState();

        // The services of the last view are not disposed: a view that outlives its turn still reads its level.
        s_editor = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        s_editor.GetRequiredService<EditorStart>().Start(new ImmediateSynchronizationContext(), Level.CreateSimpleLevel());
    }

    /// <summary>Lets the work that views started on their own (timers, delayed bindings) finish: the dispatcher runs for a short time, in several passes.</summary>
    public static void Quiesce()
    {
        for (int pass = 0; pass < 3; pass++)
        {
            Settle();
            Thread.Sleep(30);
        }

        Settle();
    }

    /// <summary>Takes the exceptions that views threw on the dispatcher since the last call (a binding or a handler that failed), which the unhandled handler swallowed.</summary>
    /// <returns>The messages.</returns>
    public static string[] TakeUnhandled()
    {
        string[] messages = [.. s_unhandled];

        s_unhandled.Clear();

        return messages;
    }

    // The folder of this process holds the user data of the run; it goes with the process.
    private static void DeleteScratch()
    {
        try
        {
            Directory.Delete(Path.Combine(Path.GetTempPath(), "ViewRender-" + Environment.ProcessId), recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A log file that is still open stays; the temporary folder is cleaned by the system.
        }
    }

    // The user data of the suite (configurations, themes, logs) goes to a folder of this process, never to the folders of the user.
    private static void IsolateUserData()
    {
        string folder = Path.Combine(Path.GetTempPath(), "ViewRender-" + Environment.ProcessId);

        _ = Directory.CreateDirectory(folder);
        Environment.SetEnvironmentVariable(SuiteUserData.EnvironmentVariable, folder);
    }

    private static void StartApplication(HostKind kind)
    {
        string scratch = Path.Combine(Path.GetTempPath(), "ViewRender-" + Environment.ProcessId);
        var options = new AppThemeOptions(ThemeSelectionStore.InMemory(null), Path.Combine(scratch, "Themes"))
        {
            TextRendering = TextRenderingStore.InMemory()
        };

        ServiceCollection services = kind switch
        {
            HostKind.Suite => WPFInitializer.InitializeWPF(options),
            _ => ShellApplication.Initialize(options, registerDialogs: null)
        };

        // The composition boundary of TombLib.WPF, which its own services still resolve through.
        // The services that the editors register themselves later, in their own startup; the dialogs that need them cannot be made without.
        services.TryAddSingleton<IColorPickerService, ColorPickerService>();
        services.TryAddSingleton<ICustomGeometrySettingsPresetIOService, CustomGeometrySettingsPresetIOService>();

        ServiceProvider provider = services.BuildServiceProvider();

        ServiceLocator.Configure(provider);
        ViewModels.Services = provider;

        ResetEditor();

        if (kind == HostKind.Ide)
        {
            // The views of the shell read their texts through the markup extension of the Toolkit, which reads this localizer; the templates map the view models to their views.
            ShellLocalization.Install(ShellLocalization.Create());

            Application.Current.Resources.MergedDictionaries.Add(
                new ResourceDictionary { Source = new Uri("pack://application:,,,/TombIDE;component/Views/ShellTemplates.xaml") });
        }

        Application.Current.DispatcherUnhandledException += (_, e) =>
        {
            Console.Error.WriteLine("  unhandled in a view: " + e.Exception.GetBaseException().Message);
            s_unhandled.Add(e.Exception.GetBaseException().GetType().Name + ": " + e.Exception.GetBaseException().Message);
            e.Handled = true;
        };
    }

    // The views hear the messages on the UI thread; here the work runs where it is posted.
    private sealed class ImmediateSynchronizationContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state)
            => d(state);

        public override void Send(SendOrPostCallback d, object? state)
            => d(state);
    }
}
