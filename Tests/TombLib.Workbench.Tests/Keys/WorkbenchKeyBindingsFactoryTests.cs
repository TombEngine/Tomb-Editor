using System.IO;
using Microsoft.Extensions.DependencyInjection;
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

        public IEnumerable<CommandDescriptor> CreateCommands()
            => [CommandDescriptor.CreateWithoutResult("build.run", CommandKind.Action, (_, _) => Task.CompletedTask)];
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
