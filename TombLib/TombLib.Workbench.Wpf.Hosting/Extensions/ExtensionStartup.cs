using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Wpf.Extensions.Panels;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Starts the extensions with the program, tells them when it is ready and when it ends, and tells the user about those that failed.
/// </summary>
/// <param name="extensions">The extensions of the program.</param>
/// <param name="program">Tells the extensions about the program.</param>
/// <param name="text">The language service.</param>
/// <param name="messages">Shows the message.</param>
/// <param name="installer">Replaces and removes extensions.</param>
/// <param name="marks">Knows which extensions ended the program while they started.</param>
/// <param name="windows">Opens the windows of the extensions over the main window.</param>
/// <param name="contents">The panels and windows of the extensions, which are thrown away when the program ends.</param>
public sealed class ExtensionStartup(
    ExtensionHost extensions, ExtensionProgram program, ILocalizationService text, IMessageService messages, ExtensionInstaller installer, ExtensionStartMarks marks, ExtensionWindows windows, ExtensionContents contents)
{
    private IReadOnlyList<string> _crashed = [];

    // How long the UI thread waits for the extensions before it does what they have left for it.
    private static readonly TimeSpan s_step = TimeSpan.FromMilliseconds(10);

    /// <summary>
    /// Replaces and removes the extensions that wait for it, and starts those that are turned on. This comes before the main window, which makes the menu and the keys of their commands.
    /// </summary>
    /// <param name="args">The arguments of the program.</param>
    public void Start(string[] args)
    {
        _crashed = marks.BlockCrashed();
        installer.ApplyChanges();
        extensions.Use(ExtensionArguments.Parse(args));
        extensions.Find();
        RunWithUiContext(() => _ = extensions.StartAsync());
    }

    /// <summary>
    /// Has the extensions hear when the program is ready and when it ends.
    /// </summary>
    /// <param name="mainWindow">The main window, before it is shown. What the program itself does with the shown window comes first, so the file that it starts with is open for the extensions.</param>
    public void Follow(Window mainWindow)
    {
        windows.Attach(mainWindow);
        mainWindow.ContentRendered += (_, _) => program.AnnounceReady();

        // WPF would end the message loop before the window tells that it was closed, and the work of the extensions may still need the loop.
        Application? application = Application.Current is { ShutdownMode: ShutdownMode.OnMainWindowClose } current ? current : null;

        if (application is not null)
            application.ShutdownMode = ShutdownMode.OnExplicitShutdown;

        mainWindow.Closed += (_, _) =>
        {
            RunWithUiContext(EndExtensions);
            application?.Shutdown();
        };
    }

    /// <summary>
    /// Tells the user which extensions failed in <see cref="Start"/> and are turned off since, which others do not start without them, and which ones ended the program the last time. It shows nothing when there are none.
    /// </summary>
    public void ShowFailures()
    {
        IEnumerable<string> crashed = extensions.Found
            .Where(extension => extension.IsBlocked && _crashed.Contains(extension.Manifest!.Id, StringComparer.OrdinalIgnoreCase))
            .Select(extension => text.Format("~TombLib.Extensions.StartCrashed", extension.Name, program.Name));

        string message = string.Join("\n\n", extensions.Failures.Select(Describe).Concat(crashed).Concat(extensions.Found.Where(static extension => extension.IsForThisRun).Select(DescribeProblem).OfType<string>()));

        if (message.Length > 0)
            messages.ShowError(message, program.Name);
    }

    // A program can come here before its message loop sets the context, and what an extension awaits has to go on in the UI thread in all programs. The user closes the window with a click, and the priority
    // of a click is too low for EndExtensions.
    private static void RunWithUiContext(Action action)
    {
        SynchronizationContext? before = SynchronizationContext.Current;

        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());

        try
        {
            action();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(before);
        }
    }

    // The message loop goes on until the extensions have ended, so work of theirs that waits for the UI thread can end: it comes back with normal priority (CallWithNormalPriority). What has a lower one is work of the program
    // for the shown window, such as a first look at it when it is idle, and that window is gone.
    private void EndExtensions()
    {
        Task ending = program.EndAsync();

        while (!ending.Wait(s_step))
            Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.Normal);

        // The extensions could still read their panels while they ended.
        contents.EndAll();
    }

    // Whoever starts an extension from the command line waits for it, and the page of the options is far away.
    private string? DescribeProblem(FoundExtension extension)
    {
        string problem = extension.Problem ?? new ExtensionLinkTexts(text, program.Name).Describe(extensions.Links.FindProblems(extension).Where(static problem => problem.KeepsFromStarting));

        return problem.Length > 0 ? text.Format("~TombLib.Extensions.StartFailedForThisRun", extension.Name, problem) : null;
    }

    // Those that need the failed one did not start either, and they stay turned on.
    private string Describe(ExtensionFailure failure)
    {
        string reason = text.Format(failure.Extension.IsForThisRun ? "~TombLib.Extensions.StartFailedForThisRun" : "~TombLib.Extensions.StartFailed", failure.Extension.Name, failure.Reason);
        string users = new ExtensionLinkTexts(text, program.Name).DescribeUsers(failure.Extension, extensions.Links.FindThoseThatNeed(failure.Extension));

        return users.Length > 0 ? $"{reason}\n{users}" : reason;
    }
}
