using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.DependencyInjection;
using TombLib.Workbench.Wpf.Input;

namespace TombLib.Workbench.Tests.Keys;

[TestClass]
public class WorkbenchKeyBindingsFactoryTests
{
    [TestMethod]
    public async Task GetAsync_CreatesOneInstanceFromEveryContributor()
    {
        string folder = Path.Combine(Path.GetTempPath(), "workbench-keys-" + Guid.NewGuid().ToString("N"));
        var focus = new FakeEditorFocus();
        var services = new ServiceCollection();

        services
            .AddSingleton<IEditorFocusProbe>(focus)
            .AddWorkbenchCommands()
            .AddCommandContributor<BuildCommands>()
            .AddWorkbenchKeyBindings(Path.Combine(folder, "keybindings.json"))
            .AddKeyBindingContributor<BuildKeys>()
            .AddKeyBindingContributor<ViewKeys>();

        try
        {
            using ServiceProvider provider = services.BuildServiceProvider();

            var factory = provider.GetRequiredService<WorkbenchKeyBindingsFactory>();
            WorkbenchKeyBindings keys = await factory.GetAsync();

            Assert.AreSame(keys, await factory.GetAsync(), "Later callers get the same instance.");
            Assert.AreEqual("F5", keys.GetDisplayText("build.run"));
            Assert.AreEqual("F8", keys.GetDisplayText("view.problems"));
            Assert.AreEqual(
                1,
                keys.FindUnknownCommands(provider.GetRequiredService<CommandHost>().Catalog).Count,
                "view.problems has a binding and no command here, which the startup check names.");

            Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(KeyTestKit.F5));
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public async Task GetAsync_DoesNotKeepAFailedLoadAndOneCallerCannotCancelTheSharedLoad()
    {
        string folder = Path.Combine(Path.GetTempPath(), "workbench-keys-" + Guid.NewGuid().ToString("N"));
        var clash = new ClashingKeys { IsEnabled = true };
        var services = new ServiceCollection();

        services
            .AddSingleton<IEditorFocusProbe>(new FakeEditorFocus())
            .AddWorkbenchCommands()
            .AddCommandContributor<BuildCommands>()
            .AddWorkbenchKeyBindings(Path.Combine(folder, "keybindings.json"))
            .AddKeyBindingContributor<BuildKeys>()
            .AddSingleton<IKeyBindingContributor>(clash);

        try
        {
            using ServiceProvider provider = services.BuildServiceProvider();

            var factory = provider.GetRequiredService<WorkbenchKeyBindingsFactory>();

            ArgumentException failure = await Assert.ThrowsExceptionAsync<ArgumentException>(() => factory.GetAsync());

            StringAssert.Contains(failure.Message, "build.run");
            StringAssert.Contains(failure.Message, "module.clash");

            clash.IsEnabled = false;

            using var canceled = new CancellationTokenSource();

            canceled.Cancel();

            try
            {
                // The load may already be done, in which case there is nothing to stop waiting for.
                await factory.GetAsync(canceled.Token);
            }
            catch (OperationCanceledException)
            {
            }

            WorkbenchKeyBindings keys = await factory.GetAsync();

            Assert.AreEqual("F5", keys.GetDisplayText("build.run"), "A failed load, and a caller that stopped waiting, poison nothing.");
            Assert.AreSame(keys, await factory.GetAsync());
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void AddWorkbenchWpf_GivesTheCommandHostTheDispatcherOfTheApplication()
    {
        WpfTestHost.Run(() =>
        {
            var services = new ServiceCollection();

            services.AddWorkbenchCommands().AddWorkbenchWpf();

            using ServiceProvider provider = services.BuildServiceProvider();

            // A scope can resolve on any thread, so the dispatcher is the one of the application and not the one of the resolving thread.
            IUiDispatcher? resolved = Task.Run(() => provider.GetRequiredService<IUiDispatcher>()).GetAwaiter().GetResult();

            Assert.IsNotNull(resolved);
            Assert.IsTrue(resolved.CheckAccess(), "The adapter wraps the UI thread, which this test runs on.");
            Assert.IsFalse(Task.Run(resolved.CheckAccess).GetAwaiter().GetResult(), "A pool thread is not the UI thread.");
            Assert.IsTrue(provider.GetRequiredService<CommandHost>().HasDispatcher, "Handlers run on the UI thread without the root passing a dispatcher.");
            Assert.AreSame(resolved, provider.GetRequiredService<IUiDispatcher>());
        });
    }

    [TestMethod]
    public void AddWorkbenchWpf_KeepsADispatcherTheHostRegisteredFirst()
    {
        var mine = InlineUiDispatcher.Instance;
        var services = new ServiceCollection();

        services.AddSingleton<IUiDispatcher>(mine).AddWorkbenchWpf();

        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.AreSame(mine, provider.GetRequiredService<IUiDispatcher>());
        Assert.AreEqual(1, services.Count(static descriptor => descriptor.ServiceType == typeof(IUiDispatcher)), "One registration, not two.");
    }

    [TestMethod]
    public void AddWorkbenchWpf_SuppliesTheEditorProbeOfTheMarkedControls()
    {
        var services = new ServiceCollection();

        services.AddWorkbenchWpf();

        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.IsInstanceOfType(provider.GetRequiredService<IEditorFocusProbe>(), typeof(EditorKeyScope));
    }

    [TestMethod]
    public void AddWorkbenchWpf_KeepsAProbeTheHostRegisteredFirst()
    {
        var focus = new FakeEditorFocus();
        var services = new ServiceCollection();

        services.AddSingleton<IEditorFocusProbe>(focus).AddWorkbenchWpf();

        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.AreSame(focus, provider.GetRequiredService<IEditorFocusProbe>());
    }

    private sealed class BuildCommands : ICommandContributor
    {
        public string Contributor => "build";

        public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
            => [CommandDescriptor.CreateWithoutResult("build.run", CommandKind.Action, (_, _) => Task.CompletedTask)];
    }

    private sealed class ClashingKeys : IKeyBindingContributor
    {
        public bool IsEnabled { get; set; }

        public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
            => IsEnabled ? [WorkbenchKeyBinding.Create("module.clash", KeyScope.Global, KeyTestKit.F5)] : [];
    }

    private sealed class BuildKeys : IKeyBindingContributor
    {
        public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
            => [WorkbenchKeyBinding.Create("build.run", KeyScope.Global, KeyTestKit.F5)];
    }

    private sealed class ViewKeys : IKeyBindingContributor
    {
        public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
            => [WorkbenchKeyBinding.Create("view.problems", KeyScope.Global, KeyTestKit.F8)];
    }
}
