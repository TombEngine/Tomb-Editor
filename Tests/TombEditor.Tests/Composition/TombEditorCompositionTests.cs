using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Agent;
using TombEditor.Commands;
using TombEditor.Commands.LevelFiles;
using TombEditor.Composition;
using TombEditor.Features.CommandPalette;
using TombEditor.Services;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.Workbench.Wpf.Commands;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The composition root of Tomb Editor: the container builds over the services that <c>WPFInitializer</c> would register, the services of the root resolve, and nothing
/// is created before a service is asked for.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TombEditorCompositionTests
{
    // The namespaces of the classes that change a level.
    private static readonly HashSet<string?> s_editNamespaces =
    [
        "TombEditor.Rooms", "TombEditor.SectorEditing", "TombEditor.Triggers", "TombEditor.Lights", "TombEditor.Objects", "TombEditor.Commands.Objects", "TombEditor.Texturing",
        "TombEditor.LevelResources"
    ];

    [TestMethod]
    public void TheContainerBuilds_AndTheHostAndTheFocusProbeResolveOnTheUserInterfaceThread()
    {
        StaUiThread.Run(() =>
        {
            using var provider = CreateProvider();

            var host = provider.GetRequiredService<CommandHost>();

            Assert.AreSame(host, provider.GetRequiredService<CommandHost>(), "There is one host.");
            Assert.AreSame(host.Catalog, provider.GetRequiredService<ICommandCatalog>());
            Assert.IsInstanceOfType(provider.GetRequiredService<IEditorFocusProbe>(), typeof(TombEditorEditingFocus));
        });
    }

    [TestMethod]
    public void TheServicesOfTheProgram_PassTheChecksOfADebugBuild_WhenTheContainerIsBuilt()
    {
        string folder = Path.Combine(Path.GetTempPath(), "te-composition-" + Guid.NewGuid().ToString("N"));
        var services = new ServiceCollection();

        // What WPFInitializer registers and a constructor of the editor's services takes. The services that it makes by factories are not checked, as no factory runs.
        services.AddTransient<ILocalizationService, LocalizationService>();
        services.AddSingleton<IMessageService, MessageBoxService>();
        services.AddTombEditorDialogServices(static () => null);
        services.AddTombEditor(
            static () => null,
            keyBindingsFile: Path.Combine(folder, "KeyBindings.json"),
            paletteRecentsFile: Path.Combine(folder, "PaletteRecents.json"),
            agentSettingsFile: Path.Combine(folder, "AgentSettings.json"));

        // A service that is made by its constructor and takes something that nobody registered, or a service of the root that takes a service of a level session, throws here.
        using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        Assert.IsFalse(Directory.Exists(folder), "Building the container makes no service, so it writes no file.");
    }

    [TestMethod]
    public void TheExit_StopsTheAgentBridge_AndClosesTheLevelSession()
    {
        string folder = Path.Combine(Path.GetTempPath(), "te-exit-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(folder);

        try
        {
            StaUiThread.Run(() =>
            {
                string agentSettingsFile = Path.Combine(folder, "AgentSettings.json");

                using (var store = new SuiteAgentSettingsStore(agentSettingsFile))
                {
                    store.Load();
                    Assert.IsTrue(store.Update(AgentTools.TombEditorId, static current => current with { Enabled = true }).IsSaved);
                }

                using var editor = UndoTestSupport.CreateEditor();
                ServiceProvider provider = CreateProgramProvider(editor, folder, agentSettingsFile);

                // What the main window and the start of the agent bridge make, as the program runs them.
                _ = provider.GetRequiredService<CommandFailureReporter>();
                _ = provider.GetRequiredService<CommandPaletteLauncher>();
                _ = provider.GetRequiredService<CommandStateRelay>();

                AgentToolController controller = TombEditorAgentStartup.StartBridge(provider);
                var sessions = provider.GetRequiredService<ILevelSessionHost>();

                sessions.Open(Level.CreateSimpleLevel());

                LevelSession session = sessions.Current ?? throw new AssertFailedException("The host opened no session.");

                Assert.IsTrue(controller.Bridge.IsRunning, "The switch is on, so the bridge serves.");

                Assert.IsTrue(provider.DisposeAtExit(TimeSpan.FromSeconds(10)), "Every service of the root ended in time.");
                Assert.IsFalse(controller.Bridge.IsRunning, "The bridge stopped with the container.");
                Assert.IsTrue(session.IsClosed, "The level session closed with the container.");
            });
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void TheRootRegistersNoInstanceOfItsOwn_ExceptTheAccessorOfTheEditor()
    {
        var services = new ServiceCollection();

        services.AddTombEditor();

        object[] own = [.. services.Select(static descriptor => descriptor.ImplementationInstance).OfType<object>().Where(static instance => instance.GetType().Namespace?.StartsWith("TombEditor", StringComparison.Ordinal) == true)];

        Assert.AreEqual(1, own.Length, "A registration that creates its service at once would run in batch mode and in a second instance.");
        Assert.IsInstanceOfType(own[0], typeof(EditorAccessor));
    }

    [TestMethod]
    public void TheAccessorHasNoEditorUntilTheSourceGivesOne()
    {
        Editor? editor = null;
        var accessor = new EditorAccessor(() => editor);

        Assert.IsFalse(accessor.IsAvailable);
        Assert.ThrowsException<InvalidOperationException>(() => accessor.Current);

        // The constructor of the editor sets Editor.Instance; the run goes on with what it was.
        Editor? previous = Editor.Instance;

        try
        {
            using var created = new Editor(new ImmediateSynchronizationContext(), TestSettings.Create(), Level.CreateSimpleLevel());

            editor = created;

            Assert.IsTrue(accessor.IsAvailable);
            Assert.AreSame(created, accessor.Current);
        }
        finally
        {
            Editor.Instance = previous;
        }
    }

    [TestMethod]
    public void TheContainerNeverOwnsTheEditor_SoDisposingItNeverDisposesTheEditor()
    {
        // Dispose of the editor leaves no trace that a test can read from outside, so the test closes the ways that the container could own it: a service that is the
        // editor or one of its narrow interfaces (a factory service that is disposable belongs to the container), and an instance of the editor in a registration.
        var services = new ServiceCollection();

        services.AddTombEditor();

        Type[] views = [typeof(IEditorMode), typeof(ILevelContext), typeof(ISelection), typeof(IUndoService)];

        Assert.IsFalse(services.Any(descriptor => descriptor.ServiceType == typeof(Editor) || views.Contains(descriptor.ServiceType)), "The editor is read from the accessor, never registered.");
        Assert.IsFalse(services.Any(static descriptor => descriptor.ImplementationInstance is Editor));
        Assert.IsFalse(services.Any(static descriptor => descriptor.ImplementationType == typeof(Editor)));
    }

    [TestMethod]
    public void EveryLevelHasEditClassesOfItsOwn_AndTheEditorOutlivesThem()
    {
        var services = new ServiceCollection();
        ISettings settings = TestSettings.Quiet();

        services.AddSingleton(settings);
        services.AddTombEditorState();

        using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        Editor? previous = Editor.Instance;
        using var editor = new Editor(new ImmediateSynchronizationContext(), settings, Level.CreateSimpleLevel(), EditorServices.From(provider));

        try
        {
            Type[] edits = [.. services.Where(static service => service.Lifetime == ServiceLifetime.Scoped).Select(static service => service.ServiceType).Where(TakesOnlyTheEditor)];

            object[] MakeAll()
                => [.. edits.Select(edit => provider.GetRequiredService<ILevelSessionHost>().Current!.Services.GetRequiredService(edit))];

            object[] first = MakeAll();
            var heard = new List<IEditorEvent>();

            editor.Level = Level.CreateSimpleLevel();
            editor.EditorEventRaised += heard.Add;
            object[] second = MakeAll();
            editor.RoomListChange();

            CollectionAssert.AreEquivalent(
                typeof(Editor).Assembly.GetTypes().Where(static type => s_editNamespaces.Contains(type.Namespace) && TakesOnlyTheEditor(type)).ToArray(),
                edits,
                "Every class of the edits is registered in the file of its area in Composition.");
            Assert.IsFalse(first.Concat(second).Any(static edit => edit is Editor));
            Assert.IsFalse(first.Intersect(second).Any(), "A class of the level before would edit that level.");
            Assert.IsTrue(heard.OfType<Editor.RoomListChangedEvent>().Any(), "The end of the first level did not end the editor.");
        }
        finally
        {
            Editor.Instance = previous;
        }

        static bool TakesOnlyTheEditor(Type type)
            => type.GetConstructors().Any(static constructor => constructor.GetParameters() is [{ } parameter] && parameter.ParameterType == typeof(Editor));
    }

    [TestMethod]
    public void TheFocusProbeIsFalseInTextInputsOnly()
    {
        StaUiThread.Run(() =>
        {
            Assert.IsFalse(new TombEditorEditingFocus(() => new TextBox()).IsEditorFocused);
            Assert.IsFalse(new TombEditorEditingFocus(() => new PasswordBox()).IsEditorFocused);
            Assert.IsFalse(new TombEditorEditingFocus(() => new ComboBox()).IsEditorFocused);

            Assert.IsTrue(new TombEditorEditingFocus(() => new Button()).IsEditorFocused);
            Assert.IsTrue(new TombEditorEditingFocus(() => null).IsEditorFocused);
        });
    }

    [TestMethod]
    public void TheKeyBindingsFileLivesBesideTheConfigurationFile()
    {
        string folder = SuiteUserData.GetToolFolder(SuiteUserData.TombEditor);

        Assert.AreEqual(folder, TombEditorUserData.ToolFolder);
        Assert.AreEqual("TombEditorKeyBindings.json", Path.GetFileName(TombEditorUserData.KeyBindingsFile));
        Assert.AreEqual(folder, Path.GetDirectoryName(TombEditorUserData.KeyBindingsFile));
    }

    // The container of the program over an editor of the test, checked as a debug build checks it and for cycles through its factories, with no file of the user.
    private static ServiceProvider CreateProgramProvider(Editor editor, string folder, string agentSettingsFile)
    {
        var services = new ServiceCollection();

        services.AddSingleton<Func<IWindowOwner?>>(static () => null);
        services.AddSingleton<IAgentApprovalPrompt>(new RecordingAgentPrompt());
        services.AddSingleton<IRecentLevelFiles>(new RecordedRecentLevelFiles());
        services.AddTransient<ILocalizationService, LocalizationService>();
        services.AddSingleton<IMessageService, MessageBoxService>();
        services.AddTombEditorDialogServices(static () => null);
        services.AddTombEditor(
            () => editor,
            keyBindingsFile: Path.Combine(folder, "KeyBindings.json"),
            paletteRecentsFile: Path.Combine(folder, "PaletteRecents.json"),
            agentSettingsFile: agentSettingsFile);

        // A dependency cycle through the factories throws with its path instead of hanging the test run, as it would hang the start of the program.
        services.GuardFactoryCycles();

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    private static ServiceProvider CreateProvider(Func<Editor?>? getEditor = null)
    {
        var services = new ServiceCollection();

        services.AddTombEditor(getEditor ?? (static () => null));

        return services.BuildServiceProvider();
    }
}
