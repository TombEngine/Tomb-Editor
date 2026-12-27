using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Settings;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The start of the extensions: only those that the user turned on run, each with its own libraries, and one that fails is turned off while the others and the editor go on.
/// </summary>
[TestClass]
public sealed class ExtensionHostTests
{
    [TestMethod]
    public async Task AnExtensionRunsOnlyWhenItIsTurnedOn()
    {
        using var rig = new Rig();
        rig.Extensions.Add("First", ExtensionFolder.OneCommand);
        rig.Extensions.Add("Second", ExtensionFolder.OneCommand);
        await rig.TurnOnAsync("test.second");

        await rig.StartAsync();

        RunningExtension running = rig.Host.Running.Single();
        ExtensionCommand command = running.Commands.Single();

        Assert.AreEqual(2, rig.Host.Found.Count);
        Assert.AreEqual("test.Second", running.Manifest.Id);
        Assert.AreEqual(("Run", "Run it", "Ctrl+Alt+R"), (command.Name, command.Title, command.DefaultKey));
        Assert.IsFalse(rig.Host.IsTurnedOn(rig.Host.Found[0]));
        Assert.IsTrue(rig.Host.IsTurnedOn(rig.Host.Found[1]));
    }

    [TestMethod]
    [DataRow("public sealed class Entry : IEditorExtension { public void Register(IExtensionRegistration registration) => throw new InvalidOperationException(\"No luck.\"); }", "No luck.")]
    [DataRow("public sealed class Entry : IEditorExtension { public Entry() => throw new InvalidOperationException(\"No start.\"); public void Register(IExtensionRegistration registration) { } }", "No start.")]
    [DataRow("public sealed class Entry : IEditorExtension { public Entry(IDisposable unknown) { } public void Register(IExtensionRegistration registration) { } }", "IDisposable")]
    [DataRow("sealed class Entry : IEditorExtension { public void Register(IExtensionRegistration registration) { } }", "has 0 public classes")]
    [DataRow("public sealed class A : IEditorExtension { public void Register(IExtensionRegistration registration) { } } public sealed class B : IEditorExtension { public void Register(IExtensionRegistration registration) { } }", "has 2 public classes")]
    [DataRow("public sealed class Entry : IEditorExtension { public void Register(IExtensionRegistration registration) { for (int i = 0; i < 2; i++) registration.Add(new ExtensionCommand(\"Run\", \"Run\", _ => Task.CompletedTask)); } }", "two commands with the name \"Run\"")]
    [DataRow("public sealed class Entry : IEditorExtension { public void Register(IExtensionRegistration registration) { for (int i = 0; i < 2; i++) registration.Add(new TextOption(\"Name\", \"Name\")); } }", "two options with the name \"Name\"")]
    [DataRow("public sealed class Entry : IEditorExtension { public void Register(IExtensionRegistration registration) => registration.Add(new ExtensionCommand(\"Run it\", \"Run\", _ => Task.CompletedTask)); }", "The name \"Run it\"")]
    [DataRow("public sealed class Entry : IEditorExtension { public void Register(IExtensionRegistration registration) => registration.Add(new ExtensionCommand(\"Run\", \"\", _ => Task.CompletedTask)); }", "Title")]
    public async Task AnExtensionThatFails_IsTurnedOffWithTheReason_AndTheOthersStart(string source, string reason)
    {
        using var rig = new Rig();
        rig.Extensions.Add("Failing", source);
        rig.Extensions.Add("Working", ExtensionFolder.OneCommand);
        await rig.TurnOnAsync("test.Failing", "test.Working");

        await rig.StartAsync();

        ExtensionFailure failure = rig.Host.Failures.Single();

        Assert.AreEqual("Failing", failure.Extension.Name);
        StringAssert.Contains(failure.Reason, reason);
        Assert.AreEqual("test.Working", rig.Host.Running.Single().Manifest.Id);
        CollectionAssert.AreEqual(new[] { "test.Working" }, rig.Settings.Get(ExtensionSettings.TurnedOn).ToArray());
    }

    [TestMethod]
    public async Task AnExtensionWithAProblem_DoesNotStart_AndStaysTurnedOn()
    {
        using var rig = new Rig();
        string folder = rig.Extensions.Add("Incomplete", ExtensionFolder.OneCommand);
        File.Delete(Path.Combine(folder, "Incomplete.dll"));
        await rig.TurnOnAsync("test.Incomplete");

        await rig.StartAsync();

        Assert.AreEqual(0, rig.Host.Running.Count + rig.Host.Failures.Count);
        Assert.IsTrue(rig.Host.IsTurnedOn(rig.Host.Found.Single()), "It runs again once its folder is complete.");
    }

    [TestMethod]
    public async Task EachExtensionGetsItsOwnVersionOfALibrary()
    {
        using var rig = new Rig();

        foreach (string number in new[] { "1", "2" })
        {
            string library = Path.Combine(Directory.CreateTempSubdirectory("Library").FullName, "SharedName.dll");
            ExtensionFolder.Compile(library, $"[assembly: System.Reflection.AssemblyVersion(\"{number}.0\")] public static class Library {{ public static string Text => \"Library {number}\"; }}");

            string folder = rig.Extensions.Add("User" + number, CommandNamedBy("Library.Text"), references: library);
            File.Move(library, Path.Combine(folder, "SharedName.dll"));
        }

        await rig.TurnOnAsync("test.User1", "test.User2");
        await rig.StartAsync();

        CollectionAssert.AreEqual(new[] { "Library 1", "Library 2" }, rig.Titles);
    }

    [TestMethod]
    public async Task ALibraryThatTheEditorHasInAnotherVersion_ComesFromTheFolderOfTheExtension()
    {
        using var rig = new Rig();
        string library = Path.Combine(Directory.CreateTempSubdirectory("Library").FullName, "CommunityToolkit.Mvvm.dll");
        ExtensionFolder.Compile(library, "[assembly: System.Reflection.AssemblyVersion(\"1.0\")] public static class Library { public static string Text => \"The library of the extension\"; }");

        string folder = rig.Extensions.Add("User", CommandNamedBy("Library.Text"), references: library);
        File.Move(library, Path.Combine(folder, "CommunityToolkit.Mvvm.dll"));

        // The test run has the library of the editor in use.
        Assert.AreNotEqual(new Version(1, 0, 0, 0), typeof(CommunityToolkit.Mvvm.Messaging.IMessenger).Assembly.GetName().Version);

        await rig.TurnOnAsync("test.User");
        await rig.StartAsync();

        CollectionAssert.AreEqual(new[] { "The library of the extension" }, rig.Titles);
    }

    [TestMethod]
    public async Task ACopyOfTheExtensionLibraryInTheFolder_IsNotUsed()
    {
        using var rig = new Rig();
        string folder = rig.Extensions.Add("User", ExtensionFolder.OneCommand);
        string library = typeof(IEditorExtension).Assembly.Location;
        File.Copy(library, Path.Combine(folder, Path.GetFileName(library)));

        await rig.TurnOnAsync("test.User");
        await rig.StartAsync();

        Assert.AreEqual(0, rig.Host.Failures.Count);
        CollectionAssert.AreEqual(new[] { "Run it" }, rig.Titles);
    }

    [TestMethod]
    public async Task TheConstructorOfAnExtensionGetsTheServicesOfTheEditor()
    {
        using var rig = new Rig();
        rig.Extensions.Add("User", """
            public sealed class Entry(IOpenLevel level, ILevelHistory history, ILevelBuilds builds, ICommandStates states, IExtensionMessages messages, IExtensionOptions options, IExtensionTexts texts, IExtensionFiles files) : IEditorExtension
            {
                public void Register(IExtensionRegistration registration)
                {
                    registration.Add(new SwitchOption("Quiet", texts["quiet"]));
                    registration.Add(new ExtensionCommand("Run", "Run", _ => Task.CompletedTask) { Unavailable = () => level.FileName });
                }
            }
            """);

        await rig.TurnOnAsync("test.User");
        await rig.StartAsync();
        Func<string?> readFileName = rig.Host.Running.Single().Commands.Single().Unavailable!;

        Assert.AreEqual("quiet", rig.Host.Running.Single().Options.Single().Title);
        Assert.IsNull(readFileName());

        rig.Level.FileName = "Another.prj2";

        Assert.AreEqual("Another.prj2", readFileName());
    }

    private static string CommandNamedBy(string expression)
        => $$"""
            public sealed class Entry : IEditorExtension
            {
                public void Register(IExtensionRegistration registration) => registration.Add(new ExtensionCommand("Run", {{expression}}, _ => Task.CompletedTask));
            }
            """;

    private sealed class TestLevel : IOpenLevel
    {
        public string? FileName { get; set; }
    }

    private sealed class Rig : IDisposable
    {
        private readonly TombEditorSettingsHost _settingsHost = TombEditorSettingsHost.CreateInMemory();

        public Rig()
        {
            var environment = new ExtensionEnvironment(Extensions.Path, Path.Combine(Extensions.Path, "Data"), static () => "en");
            var notifications = new RecordedNotifications();

            Host = new(environment, new(new(Level, new NoHistory(), new LevelBuilds(notifications), new CommandStateRequests(), notifications, Settings, environment)), Settings);
        }

        public ExtensionFolder Extensions { get; } = new();

        public TestLevel Level { get; } = new();

        public ISettings Settings => _settingsHost.Settings;

        public ExtensionHost Host { get; }

        public string[] Titles => [.. Host.Running.SelectMany(static extension => extension.Commands).Select(static command => command.Title)];

        public Task TurnOnAsync(params string[] ids)
            => Settings.SetAsync(ExtensionSettings.TurnedOn, ids);

        public Task StartAsync()
        {
            Host.Find();

            return Host.StartAsync();
        }

        public void Dispose()
        {
            _settingsHost.Dispose();
            Extensions.Dispose();
        }
    }
}
