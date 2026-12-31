using TestSupport;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// The start of the extensions: only those that the user turned on run, each with its own libraries, and one that fails is turned off while the others and the program go on.
/// </summary>
[TestClass]
public sealed class ExtensionHostTests
{
    [TestMethod]
    public async Task AnExtensionRunsOnlyWhenItIsTurnedOn()
    {
        using var rig = new ExtensionRig();
        rig.Extensions.Add("First", ExtensionFolder.OneCommand);
        rig.Extensions.Add("Second", ExtensionFolder.OneCommand);
        await rig.StartAsync("test.second");

        RunningExtension running = rig.Host.Running.Single();
        ExtensionCommand command = running.Commands.Single();

        Assert.AreEqual(2, rig.Host.Found.Count);
        Assert.AreEqual("test.Second", running.Manifest.Id);
        Assert.AreEqual(("Run", "Run it", "Ctrl+Alt+R"), (command.Name, command.Title, command.DefaultKey));
        Assert.IsFalse(rig.Host.IsTurnedOn(rig.Host.Found[0]));
        Assert.IsTrue(rig.Host.IsTurnedOn(rig.Host.Found[1]));
    }

    [TestMethod]
    [DataRow("public sealed class Entry : IExtension { public void Register(IExtensionRegistration registration) => throw new InvalidOperationException(\"No luck.\"); }", "No luck.")]
    [DataRow("public sealed class Entry : IExtension { public Entry() => throw new InvalidOperationException(\"No start.\"); public void Register(IExtensionRegistration registration) { } }", "No start.")]
    [DataRow("public sealed class Entry : IExtension { public Entry(IDisposable unknown) { } public void Register(IExtensionRegistration registration) { } }", "IDisposable")]
    [DataRow("public sealed class Entry : IExtension { public Entry() { } public Entry(IProgram program) { } public void Register(IExtensionRegistration registration) { } }", "2 public constructors")]
    [DataRow("public sealed class Entry : IExtension { public void Register(IExtensionRegistration registration) => registration.Share<IDisposable>(null); }", "cannot share IDisposable")]
    [DataRow("sealed class Entry : IExtension { public void Register(IExtensionRegistration registration) { } }", "has 0 public classes")]
    [DataRow("public sealed class A : IExtension { public void Register(IExtensionRegistration registration) { } } public sealed class B : IExtension { public void Register(IExtensionRegistration registration) { } }", "has 2 public classes")]
    [DataRow("public sealed class Entry : IExtension { public void Register(IExtensionRegistration registration) { for (int i = 0; i < 2; i++) registration.Add(new ExtensionCommand(\"Run\", \"Run\", _ => Task.CompletedTask)); } }", "two commands with the name \"Run\"")]
    [DataRow("public sealed class Entry : IExtension { public void Register(IExtensionRegistration registration) { for (int i = 0; i < 2; i++) registration.Add(new TextOption(\"Name\", \"Name\")); } }", "two options with the name \"Name\"")]
    [DataRow("public sealed class Entry : IExtension { public void Register(IExtensionRegistration registration) => registration.Add(new NumberOption(\"Name\", \"Name\", 5, 0, 1)); }", "cannot have its own default")]
    [DataRow("public sealed class Entry : IExtension { public void Register(IExtensionRegistration registration) => registration.Add(new TextOption(\"Name\", \"Name\") { EnabledBy = new SwitchOption(\"Other\", \"Other\") }); }", "\"Other\", which has to be added before it")]
    [DataRow("public sealed class Entry : IExtension { public void Register(IExtensionRegistration registration) => registration.Add(new TextOption(\"Name\", \"Name\") { DisabledBy = new SwitchOption(\"Other\", \"Other\") }); }", "disabled by the switch \"Other\", which has to be added before it")]
    [DataRow("public sealed class Entry : IExtension { public void Register(IExtensionRegistration registration) { var hidden = new SwitchOption(\"Other\", \"Other\") { IsOnPage = false }; registration.Add(hidden); registration.Add(new TextOption(\"Name\", \"Name\") { EnabledBy = hidden }); } }", "\"Other\", which the user cannot see")]
    [DataRow("public sealed class Entry : IExtension { public void Register(IExtensionRegistration registration) => registration.Add(new TextOption(\"Name\", \"Name\") { Section = new OptionSection(\" \") }); }", "has no title")]
    [DataRow("public sealed class Entry : IExtension { public void Register(IExtensionRegistration registration) => registration.Add(new ExtensionCommand(\"Run it\", \"Run\", _ => Task.CompletedTask)); }", "The name \"Run it\"")]
    [DataRow("public sealed class Entry : IExtension { public void Register(IExtensionRegistration registration) => registration.Add(new ExtensionCommand(\"Run\", \"\", _ => Task.CompletedTask)); }", "Title")]
    public async Task AnExtensionThatFails_IsTurnedOffWithTheReason_AndTheOthersStart(string source, string reason)
    {
        using var rig = new ExtensionRig();
        rig.Extensions.Add("Failing", source);
        rig.Extensions.Add("Working", ExtensionFolder.OneCommand);
        await rig.StartAsync("test.Failing", "test.Working");

        ExtensionFailure failure = rig.Host.Failures.Single();

        Assert.AreEqual("Failing", failure.Extension.Name);
        StringAssert.Contains(failure.Reason, reason);
        Assert.AreEqual("test.Working", rig.Host.Running.Single().Manifest.Id);
        CollectionAssert.AreEqual(new[] { "test.Working" }, rig.Settings.TurnedOn.ToArray());
    }

    [TestMethod]
    [DataRow("", 1)]
    [DataRow("throw new InvalidOperationException(\"No luck.\");", 0)]
    public async Task OnlyAnExtensionThatRuns_HearsANotice(string end, int heard)
    {
        using var rig = new ExtensionRig();
        rig.Extensions.Add("User", $$"""
            public sealed class Entry(IProgram program, IExtensionMessages messages) : IExtension
            {
                public void Register(IExtensionRegistration registration)
                {
                    program.Ready += async _ => messages.Show("Ready");
                    {{end}}
                }
            }
            """);

        await rig.StartAsync("test.User");
        rig.Get<ExtensionProgram>().AnnounceReady();

        Assert.AreEqual(heard, rig.Host.Running.Count);
        Assert.AreEqual(heard, rig.Messages.All.Count);
    }

    [TestMethod]
    public void AnExtensionCannotAddAKindOfOption()
    {
        using var folder = new ExtensionFolder();

        var refusal = Assert.ThrowsException<AssertFailedException>(() => folder.Add("Own", "public sealed record ColorOption(string Name, string Title, int Default) : ExtensionOption<int>(Name, Title, Default);"));

        StringAssert.Contains(refusal.Message, "inaccessible due to its protection level");
    }

    [TestMethod]
    public async Task AnExtensionWithAProblem_DoesNotStart_AndStaysTurnedOn()
    {
        using var rig = new ExtensionRig();
        string folder = rig.Extensions.Add("Incomplete", ExtensionFolder.OneCommand);
        File.Delete(Path.Combine(folder, "Incomplete.dll"));
        await rig.StartAsync("test.Incomplete");

        Assert.AreEqual(0, rig.Host.Running.Count + rig.Host.Failures.Count);
        Assert.IsTrue(rig.Host.IsTurnedOn(rig.Host.Found.Single()), "It runs again once its folder is complete.");
    }

    [TestMethod]
    public async Task EachExtensionGetsItsOwnVersionOfALibrary()
    {
        using var rig = new ExtensionRig();

        foreach (string number in new[] { "1", "2" })
        {
            string library = Path.Combine(Directory.CreateTempSubdirectory("Library").FullName, "SharedName.dll");
            ExtensionFolder.Compile(library, $"[assembly: System.Reflection.AssemblyVersion(\"{number}.0\")] public static class Library {{ public static string Text => \"Library {number}\"; }}");

            string folder = rig.Extensions.Add("User" + number, CommandNamedBy("Library.Text"), references: library);
            File.Move(library, Path.Combine(folder, "SharedName.dll"));
        }

        await rig.StartAsync("test.User1", "test.User2");

        CollectionAssert.AreEqual(new[] { "Library 1", "Library 2" }, rig.Titles);
    }

    [TestMethod]
    public async Task ALibraryThatTheProgramHasInAnotherVersion_ComesFromTheFolderOfTheExtension()
    {
        using var rig = new ExtensionRig();
        string library = Path.Combine(Directory.CreateTempSubdirectory("Library").FullName, "CommunityToolkit.Mvvm.dll");
        ExtensionFolder.Compile(library, "[assembly: System.Reflection.AssemblyVersion(\"1.0\")] public static class Library { public static string Text => \"The library of the extension\"; }");

        string folder = rig.Extensions.Add("User", CommandNamedBy("Library.Text"), references: library);
        File.Move(library, Path.Combine(folder, "CommunityToolkit.Mvvm.dll"));

        // The test run has the library of the program in use.
        Assert.AreNotEqual(new Version(1, 0, 0, 0), typeof(CommunityToolkit.Mvvm.Messaging.IMessenger).Assembly.GetName().Version);

        await rig.StartAsync("test.User");

        CollectionAssert.AreEqual(new[] { "The library of the extension" }, rig.Titles);
    }

    [TestMethod]
    public async Task ALeftoverLibraryThatTheDepsFileDoesNotName_DoesNotReplaceTheOneOfTheProgram()
    {
        using var rig = new ExtensionRig();
        string folder = rig.Extensions.Add("User", CommandNamedBy("typeof(CommunityToolkit.Mvvm.Messaging.IMessenger).Name"));
        ExtensionFolder.AddDependencies(folder, "User");
        File.WriteAllText(Path.Combine(folder, "CommunityToolkit.Mvvm.dll"), "This is no DLL.");
        await rig.StartAsync("test.User");

        Assert.AreEqual(string.Empty, string.Join(", ", rig.Host.Failures.Select(static failure => failure.Reason)));
        CollectionAssert.AreEqual(new[] { "IMessenger" }, rig.Titles);
    }

    [TestMethod]
    public async Task ACopyOfTheExtensionLibraryInTheFolder_IsNotUsed()
    {
        using var rig = new ExtensionRig();
        string folder = rig.Extensions.Add("User", ExtensionFolder.OneCommand);
        string library = typeof(IExtension).Assembly.Location;
        File.Copy(library, Path.Combine(folder, Path.GetFileName(library)));

        await rig.StartAsync("test.User");

        Assert.AreEqual(0, rig.Host.Failures.Count);
        CollectionAssert.AreEqual(new[] { "Run it" }, rig.Titles);
    }

    [TestMethod]
    public async Task TheConstructorOfAnExtensionGetsTheServicesOfTheProgram()
    {
        using var rig = new ExtensionRig();
        rig.Extensions.Add("User", """
            public sealed class Entry(IProgram program, ICommandStates states, IExtensionMessages messages, IExtensionOptions options, IExtensionTexts texts, IExtensionFiles files) : IExtension
            {
                public void Register(IExtensionRegistration registration)
                {
                    registration.Add(new SwitchOption("Quiet", texts["quiet"]));
                    registration.Add(new ExtensionCommand("Run", "Run", _ => Task.CompletedTask) { Unavailable = () => program.Name });
                }
            }
            """);

        await rig.StartAsync("test.User");
        RunningExtension running = rig.Host.Running.Single();

        Assert.AreEqual("quiet", running.Options.Single().Title);
        Assert.AreEqual("Test Program", running.Commands.Single().Unavailable!());
    }

    private static string CommandNamedBy(string expression)
        => $$"""
            public sealed class Entry : IExtension
            {
                public void Register(IExtensionRegistration registration) => registration.Add(new ExtensionCommand("Run", {{expression}}, _ => Task.CompletedTask));
            }
            """;
}
