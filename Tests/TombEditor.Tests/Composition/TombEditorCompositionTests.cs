using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Services;
using TombEditor.Settings;
using TombEditor.Tests.Characterization;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The composition root of Tomb Editor: the container builds over the services that <c>WPFInitializer</c> would register, the services of the root resolve, and nothing
/// is created before a service is asked for.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TombEditorCompositionTests
{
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
            using var created = new Editor(new ImmediateSynchronizationContext(), new Configuration(), Level.CreateSimpleLevel());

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

        Type[] views = [typeof(IEditorChanges), typeof(IEditorConfiguration), typeof(IEditorMode), typeof(ILevelContext), typeof(ISelection), typeof(IShellCommands), typeof(IUndoService)];

        Assert.IsFalse(services.Any(descriptor => descriptor.ServiceType == typeof(Editor) || views.Contains(descriptor.ServiceType)), "The editor is read from the accessor, never registered.");
        Assert.IsFalse(services.Any(static descriptor => descriptor.ImplementationInstance is Editor));
        Assert.IsFalse(services.Any(static descriptor => descriptor.ImplementationType == typeof(Editor)));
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
        string folder = SuiteUserData.GetToolFolder(new Configuration().ToolName);

        Assert.AreEqual(folder, TombEditorUserData.ToolFolder);
        Assert.AreEqual("TombEditorKeyBindings.json", Path.GetFileName(TombEditorUserData.KeyBindingsFile));
        Assert.AreEqual(folder, Path.GetDirectoryName(TombEditorUserData.KeyBindingsFile));
    }

    private static ServiceProvider CreateProvider(Func<Editor?>? getEditor = null)
    {
        var services = new ServiceCollection();

        services.AddTombEditor(getEditor ?? (static () => null));

        return services.BuildServiceProvider();
    }
}
