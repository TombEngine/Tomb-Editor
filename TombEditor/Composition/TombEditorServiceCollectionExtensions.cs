#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using NLog;
using NLog.Extensions.Logging;
using System;
using TombEditor.Commands;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.DependencyInjection;

namespace TombEditor.Composition;

/// <summary>
/// The composition root of Tomb Editor: what the program needs besides what <c>WPFInitializer</c> registers (WPF, the theme and the dialog services).
/// </summary>
public static class TombEditorServiceCollectionExtensions
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Registers the editor accessor, the focus probe of the key bindings and the command host of the workbench.
    /// </summary>
    /// <param name="services">The service collection, as <c>WPFInitializer.InitializeWPF</c> made it.</param>
    /// <param name="getEditor">Returns the editor, or <see langword="null"/> to use <see cref="Editor.Instance"/>; a test gives the editor it owns.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// <para>
    /// Every registration is lazy: nothing is created until a service is asked for, so batch mode and a second instance, which build the container and never
    /// use the host, pay nothing. The container is built before the <see cref="Editor"/> exists, so the editor comes through the <see cref="EditorAccessor"/>.
    /// </para>
    /// <para>
    /// The probe that tells where the editor tier of the key bindings applies is registered before <c>AddWorkbenchWpf</c>, which keeps what is there
    /// (see <see cref="TombEditorEditingFocus"/>). No key is bound to the host yet.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddTombEditor(this IServiceCollection services, Func<Editor?>? getEditor = null)
    {
        services.AddLogging(static builder => builder.AddNLog());

        services.AddSingleton(getEditor is null ? new EditorAccessor() : new EditorAccessor(getEditor));

        services.AddSingleton<IEditorFocusProbe, TombEditorEditingFocus>();
        services.AddWorkbenchWpf();
        services.AddWorkbenchCommands(CreateHostOptions);

        return services;
    }

    private static CommandHostOptions CreateHostOptions(IServiceProvider provider)
        => new()
        {
            Dispatcher = provider.GetService<IUiDispatcher>(),
            ReportFault = static exception => s_logger.Error(exception, "A command or a surface of Tomb Editor failed.")
        };
}
