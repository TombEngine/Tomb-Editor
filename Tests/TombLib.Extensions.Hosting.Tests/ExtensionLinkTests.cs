using System.Text;
using TestSupport;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// Extensions that work with each other: a giver shares an object under an interface of its shared DLL, and a user gets it by its constructor. A user whose giver cannot be used does not start,
/// unless the giver is optional.
/// </summary>
[TestClass]
public sealed class ExtensionLinkTests
{
    private const string Shared = "public interface IFormats { string Describe(Format format); void Add(Format format); } public interface IUnused { } public sealed record Format(string Name, int Size);";

    /// <summary>An exporter whose command names the formats that others added.</summary>
    private const string Exporter = """
        public sealed class Entry : IExtension, IFormats
        {
            private string _names = "none";

            public void Add(Format format) => _names = _names == "none" ? format.Name : _names + ", " + format.Name;
            public string Describe(Format format) => format.Name + " of " + format.Size;

            public void Register(IExtensionRegistration registration)
            {
                registration.Share<IFormats>(this);
                registration.Add(new ExtensionCommand("Export", "Export", _ => Task.CompletedTask) { Unavailable = () => _names });
            }
        }
        """;

    /// <summary>A user that adds a format and has a command with what the giver answered.</summary>
    private const string User = """
        #nullable enable
        public sealed class Entry(IFormats? formats) : IExtension
        {
            public void Register(IExtensionRegistration registration)
            {
                formats?.Add(new Format("glTF", 5));
                registration.Add(new ExtensionCommand("Run", formats?.Describe(new Format("OBJ", 3)) ?? "alone", _ => Task.CompletedTask));
            }
        }
        """;

    [TestMethod]
    public async Task AUserGetsTheObjectOfTheGiver_WhichStartsFirst()
    {
        using var rig = new Rig();
        rig.AddExporter();
        rig.AddUser("Adder", User.Replace("?", string.Empty).Replace(" \"alone\"", string.Empty), hasCopy: false);
        await rig.Program.StartAsync("test.Adder", "test.Exporter");

        Assert.AreEqual(string.Empty, string.Join(", ", rig.Program.Host.Failures.Select(static failure => failure.Reason)));
        CollectionAssert.AreEqual(new[] { "Export", "OBJ of 3" }, rig.Program.Titles, "The giver starts before the user, whatever their names are.");
        Assert.AreEqual("glTF", rig.Program.Host.Running[0].Commands.Single().Unavailable!());
        Assert.AreEqual(0, rig.Program.Host.Links.FindProblems(rig.Find("Adder")).Count);
    }

    [TestMethod]
    public async Task ACopyOfTheSharedDll_IsNotUsedWhileTheGiverRuns()
    {
        using var rig = new Rig();
        rig.AddExporter();
        rig.AddUser("Adder", User, isOptional: true);
        await rig.Program.StartAsync("test.Adder", "test.Exporter");

        CollectionAssert.AreEqual(new[] { "Export", "OBJ of 3" }, rig.Program.Titles);
    }

    [TestMethod]
    [DataRow("off", ExtensionLinkProblemKind.TurnedOff)]
    [DataRow("missing", ExtensionLinkProblemKind.Missing)]
    [DataRow("1.1", ExtensionLinkProblemKind.TooOld)]
    [DataRow("2.0", ExtensionLinkProblemKind.TooNew)]
    [DataRow("damaged", ExtensionLinkProblemKind.CannotStart)]
    [DataRow("failing", ExtensionLinkProblemKind.Failed)]
    public async Task WithoutTheGiver_OnlyThoseStartForWhichItIsOptional(string giver, ExtensionLinkProblemKind kind)
    {
        using var rig = new Rig();

        if (giver != "missing")
            rig.AddExporter(giver is "1.1" or "2.0" ? giver : "1.2", giver == "failing" ? Exporter.Replace("registration.Add(", "throw new InvalidOperationException(\"No luck.\"); registration.Add(") : Exporter);

        if (giver == "damaged")
            File.WriteAllText(Path.Combine(rig.Program.Extensions.Path, "Exporter", "Exporter.dll"), "This is no DLL.");

        rig.AddUser("Needy", User);
        rig.AddUser("Relaxed", User, isOptional: true);
        await rig.Program.StartAsync(giver == "off" ? ["test.Needy", "test.Relaxed"] : ["test.Needy", "test.Relaxed", "test.Exporter"]);

        CollectionAssert.AreEqual(new[] { "alone" }, rig.Program.Titles.Except(["Export"]).ToArray());
        CollectionAssert.IsSubsetOf(new[] { "test.Needy", "test.Relaxed" }, rig.Program.Settings.TurnedOn.ToArray(), "The user starts again once the giver does.");
        Assert.AreEqual(giver == "failing" ? "Exporter" : string.Empty, string.Join(", ", rig.Program.Host.Failures.Select(static failure => failure.Extension.Name)));

        ExtensionLinkProblem needed = rig.Program.Host.Links.FindProblems(rig.Find("Needy")).Single();
        ExtensionLinkProblem optional = rig.Program.Host.Links.FindProblems(rig.Find("Relaxed")).Single();

        Assert.AreEqual((kind, true, "test.Exporter"), (needed.Kind, needed.KeepsFromStarting, needed.Use.Id));
        Assert.AreEqual((kind, false), (optional.Kind, optional.KeepsFromStarting));
        Assert.AreEqual(giver == "missing" ? 0 : 1, needed.Extensions.Count);
    }

    [TestMethod]
    public async Task AGiverWhoseDescriptionIsNoUtf8_IsMissingForItsUsers_AndTheOthersStart()
    {
        using var rig = new Rig();
        rig.AddExporter();
        rig.AddUser("Needy", User);
        rig.AddUser("Relaxed", User, isOptional: true);
        string file = Path.Combine(rig.Program.Extensions.Path, "Exporter", ExtensionManifestReader.FileName);
        File.WriteAllBytes(file, Encoding.Latin1.GetBytes(File.ReadAllText(file).Replace("Someone", "M\u00fcller")));
        await rig.Program.StartAsync("test.Exporter", "test.Needy", "test.Relaxed");

        CollectionAssert.AreEqual(new[] { "alone" }, rig.Program.Titles);
        StringAssert.Contains(rig.Find("Exporter").Problem, "is damaged");
        Assert.AreEqual(ExtensionLinkProblemKind.Missing, rig.Program.Host.Links.FindProblems(rig.Find("Needy")).Single().Kind);
    }

    [TestMethod]
    public async Task ThreeInAChain_StartFromTheFirstGiverOn_AndNoneStartsWithoutIt()
    {
        using var rig = new Rig();
        string shared = rig.AddExporter();
        string named = rig.AddGiver("Middle", "public interface INames { string Name { get; } }", """
            public sealed class Entry(IFormats formats) : IExtension, INames
            {
                public string Name => formats.Describe(new Format("OBJ", 3));
                public void Register(IExtensionRegistration registration) => registration.Share<INames>(this);
            }
            """, "1.0", shared);

        rig.Use("Middle", "test.Exporter", "1.2");
        rig.Program.Extensions.Add("Adder", """
            public sealed class Entry(INames names) : IExtension
            {
                public void Register(IExtensionRegistration registration) => registration.Add(new ExtensionCommand("Run", names.Name, _ => Task.CompletedTask));
            }
            """, references: named);
        rig.Use("Adder", "test.Middle", "1.0");

        await rig.Program.StartAsync("test.Adder", "test.Middle", "test.Exporter");

        Assert.AreEqual("Exporter, Middle, Adder", string.Join(", ", rig.Program.Host.Running.Select(static extension => extension.Manifest.Name)));
        Assert.AreEqual("OBJ of 3", rig.Program.Titles[^1]);

        // The switch of the first giver is turned off, and the answers follow it.
        await rig.Program.Settings.SetTurnedOnAsync(["test.Adder", "test.Middle"]);
        ExtensionLinks links = rig.Program.Host.Links;

        Assert.AreEqual("Adder, Middle", string.Join(", ", links.FindThoseThatNeed(rig.Find("Exporter")).Select(static extension => extension.Name)));
        Assert.AreEqual(ExtensionLinkProblemKind.TurnedOff, links.FindProblems(rig.Find("Middle")).Single().Kind);
        Assert.AreEqual(ExtensionLinkProblemKind.CannotStart, links.FindProblems(rig.Find("Adder")).Single().Kind);
    }

    [TestMethod]
    public async Task ACircleOfExtensionsThatNeedEachOther_IsRefused_AndTheOthersStart()
    {
        using var rig = new Rig();

        foreach (string name in new[] { "A", "B", "C", "D", "Other" })
            rig.Program.Extensions.Add(name, ExtensionFolder.OneCommand);

        rig.Use("A", "test.B", "1.0");
        rig.Use("B", "test.C", "1.0");
        rig.Use("C", "test.A", "1.0");
        rig.Use("D", "test.A", "1.0");
        await rig.Program.StartAsync("test.A", "test.B", "test.C", "test.D", "test.Other");

        Assert.AreEqual("Other", string.Join(", ", rig.Program.Host.Running.Select(static extension => extension.Manifest.Name)));

        ExtensionLinkProblem circle = rig.Program.Host.Links.FindProblems(rig.Find("B")).Single();

        Assert.AreEqual((ExtensionLinkProblemKind.Circle, true), (circle.Kind, circle.KeepsFromStarting));
        Assert.AreEqual("B, C, A", string.Join(", ", circle.Extensions.Select(static extension => extension.Name)));
        Assert.AreEqual(ExtensionLinkProblemKind.CannotStart, rig.Program.Host.Links.FindProblems(rig.Find("D")).Single().Kind, "It is outside of the circle.");
    }

    [TestMethod]
    [DataRow("1.2", false, "Export, OBJ of 3")]
    [DataRow("1.2", true, "alone, Export", DisplayName = "Both links are optional, and the one of the first id counts")]
    [DataRow("2.0", false, "Export, OBJ of 3")]
    [DataRow("2.0", true, "Export, OBJ of 3")]
    public async Task AGiverThatCanAlsoWorkWithItsUser_RunsWithIt(string version, bool isOptional, string titles)
    {
        using var rig = new Rig();
        rig.AddExporter();
        rig.AddUser("Format", User, isOptional);
        rig.Use("Exporter", "test.Format", version, isOptional: true);
        await rig.Program.StartAsync("test.Exporter", "test.Format");

        Assert.AreEqual(string.Empty, string.Join(", ", rig.Program.Host.Failures.Select(static failure => failure.Reason)));
        Assert.AreEqual(titles, string.Join(", ", rig.Program.Titles));
    }

    [TestMethod]
    public async Task AGiverThatIsTurnedOff_DoesNotDecideTheOrder()
    {
        using var rig = new Rig();
        rig.AddExporter();
        rig.Program.Extensions.Add("Middle", ExtensionFolder.OneCommand);
        rig.AddUser("Needy", User);
        rig.Use("Exporter", "test.Middle", "1.0", isOptional: true);
        rig.Use("Middle", "test.Needy", "1.0");
        await rig.Program.StartAsync("test.Exporter", "test.Needy");

        Assert.AreEqual(string.Empty, string.Join(", ", rig.Program.Host.Failures.Select(static failure => failure.Reason)));
        CollectionAssert.AreEqual(new[] { "Export", "OBJ of 3" }, rig.Program.Titles);
    }

    [TestMethod]
    public async Task TwoGiversWithASharedDllOfTheSameName_KeepTheirUserFromStarting_WhichStaysTurnedOn()
    {
        using var rig = new Rig();
        string library = rig.AddExporter();
        string folder = rig.Program.Extensions.Add("Second", "public sealed class Entry : IExtension, IUnused { public void Register(IExtensionRegistration registration) => registration.Share<IUnused>(this); }", references: library);
        File.Copy(library, Path.Combine(folder, Path.GetFileName(library)));
        ExtensionFolder.AddToDescription(folder, $"\"shares\": \"{Path.GetFileName(library)}\"");
        rig.Program.Extensions.Add("User", "public sealed class Entry(IFormats formats, IUnused unused) : IExtension { public void Register(IExtensionRegistration registration) { } }", references: library);
        ExtensionFolder.AddToDescription(Path.Combine(rig.Program.Extensions.Path, "User"), "\"uses\": [{ \"id\": \"test.Exporter\", \"version\": \"1.2\" }, { \"id\": \"test.Second\", \"version\": \"1.2\" }]");
        await rig.Program.StartAsync("test.Exporter", "test.Second", "test.User");

        Assert.AreEqual(string.Empty, string.Join(", ", rig.Program.Host.Failures.Select(static failure => failure.Reason)));
        CollectionAssert.Contains(rig.Program.Settings.TurnedOn.ToArray(), "test.User");
        Assert.AreEqual(ExtensionLinkProblemKind.SameLibrary, rig.Program.Host.Links.FindProblems(rig.Find("User")).Single().Kind);
    }

    [TestMethod]
    [DataRow("registration.Share<IFormats>(this);", "shares IFormats twice")]
    [DataRow("registration.Share<Entry>(this);", "cannot share Entry")]
    [DataRow("registration.Share(new Format(\"\", 0));", "cannot share Format")]
    public async Task AnObjectThatCannotBeShared_EndsTheStartOfTheGiver(string call, string reason)
    {
        using var rig = new Rig();
        rig.AddExporter("1.2", Exporter.Replace("registration.Add(", call + " registration.Add("));
        await rig.Program.StartAsync("test.Exporter");

        StringAssert.Contains(rig.Program.Host.Failures.Single().Reason, reason);
    }

    [TestMethod]
    public async Task AnOptionalUserWithoutItsCopyOfTheSharedDll_FailsWithTheReason()
    {
        using var rig = new Rig();
        rig.AddUser("Adder", User, isOptional: true, hasCopy: false);
        await rig.Program.StartAsync("test.Adder");

        string reason = rig.Program.Host.Failures.Single().Reason;

        StringAssert.Contains(reason, "Exporter.Shared.dll, which is not in its folder");
        StringAssert.Contains(reason, "a copy");
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("public sealed class Own : IFormats { public string Describe(Format format) => string.Empty; public void Add(Format format) { } }", DisplayName = "With a public class that implements the missing interface")]
    public async Task AGiverWithAnotherVersionOfTheSharedDll_EndsTheStartOfTheUserWithTheReason(string more)
    {
        using var rig = new Rig();
        rig.AddGiver("Exporter", "public interface IOld { }", ExtensionFolder.OneCommand, "1.2");
        rig.AddUser("Adder", User + more, isOptional: true);
        await rig.Program.StartAsync("test.Exporter", "test.Adder");

        string reason = rig.Program.Host.Failures.Single().Reason;

        StringAssert.Contains(reason, "The extension asks for IFormats");
        StringAssert.Contains(reason, "another version");
        StringAssert.Contains(reason, "Exporter.Shared");
    }

    [TestMethod]
    [DataRow(false, "alone")]
    [DataRow(true, "Export, OBJ of 3")]
    public async Task ACopyThatTheDepsFileDoesNotName_IsUsedOnlyWithoutTheGiver(bool isGiverOn, string titles)
    {
        using var rig = new Rig();
        rig.AddExporter();
        rig.AddUser("Format", User, isOptional: true);
        string folder = Path.Combine(rig.Program.Extensions.Path, "Format");

        // The build did not copy the shared DLL, and the author puts it into the folder by hand.
        ExtensionFolder.AddDependencies(folder, "Format");

        // The library of the extensions is always the one of the program.
        File.WriteAllText(Path.Combine(folder, "TombLib.Extensions.dll"), "This is no DLL.");
        await rig.Program.StartAsync(isGiverOn ? ["test.Exporter", "test.Format"] : ["test.Format"]);

        Assert.AreEqual(string.Empty, string.Join(", ", rig.Program.Host.Failures.Select(static failure => failure.Reason)));
        Assert.AreEqual(titles, string.Join(", ", rig.Program.Titles));
    }

    // The code is the example in the documentation of IExtensionRegistration.Share.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task TheDocumentedExample_WorksWithAndWithoutTheGiver(bool isGiverOn)
    {
        const string SharedFormats = "using System; using System.Threading.Tasks; public interface IExportFormats { void Add(string title, Func<string, Task> write); }";
        const string Giver = """
            using System.Collections.Generic;

            public sealed class Exporter : IExtension, IExportFormats
            {
                private readonly Dictionary<string, Func<string, Task>> _formats = [];

                public void Add(string title, Func<string, Task> write) => _formats.Add(title, write);

                public void Register(IExtensionRegistration registration)
                {
                    registration.Share<IExportFormats>(this);
                    registration.Add(new ExtensionCommand("Export", "Export", _ => _formats["Plain text"]("Level.txt")));
                }
            }
            """;
        const string PlainText = """
            #nullable enable
            public sealed class PlainText(IExportFormats? formats) : IExtension
            {
                public void Register(IExtensionRegistration registration)
                {
                    registration.Add(new ExtensionCommand("Write", "Write as plain text", _ => WriteAsync("Level.txt")));
                    formats?.Add("Plain text", WriteAsync);
                }

                private static Task WriteAsync(string file) => System.IO.File.WriteAllTextAsync(file, "A level");
            }
            """;

        using var rig = new Rig();
        string file = Path.Combine(rig.Program.Extensions.Path, "Written.txt");
        string library = rig.AddGiver("Exporter", SharedFormats, Giver.Replace("Level.txt", file.Replace('\\', '/')), "1.2");
        string folder = rig.Program.Extensions.Add("PlainText", PlainText, references: library);
        File.Copy(library, Path.Combine(folder, Path.GetFileName(library)));
        rig.Use("PlainText", "test.Exporter", "1.2", isOptional: true);
        await rig.Program.StartAsync(isGiverOn ? ["test.Exporter", "test.PlainText"] : ["test.PlainText"]);

        Assert.AreEqual(string.Empty, string.Join(", ", rig.Program.Host.Failures.Select(static failure => failure.Reason)));

        if (isGiverOn)
        {
            await rig.Program.Host.Running[0].Commands.Single().RunAsync(new CommandRun());
            Assert.AreEqual("A level", File.ReadAllText(file));
        }
    }

    [TestMethod]
    public async Task AnInterfaceThatTheGiverDoesNotShare_EndsTheStartOfTheUser()
    {
        using var rig = new Rig();
        rig.AddExporter();
        rig.AddUser("Adder", "public sealed class Entry(IUnused unused) : IExtension { public void Register(IExtensionRegistration registration) { } }");
        await rig.Program.StartAsync("test.Adder", "test.Exporter");

        ExtensionFailure failure = rig.Program.Host.Failures.Single();

        Assert.AreEqual("Adder", failure.Extension.Name);
        StringAssert.Contains(failure.Reason, "IUnused");
    }

    /// <summary>A program with an exporter that shares its formats, and extensions that use it.</summary>
    private sealed class Rig : IDisposable
    {
        // Compiled on its own, so a user can be built without the giver.
        private readonly string _library = CompileLibrary("Exporter", Shared);

        public ExtensionRig Program { get; } = new();

        public FoundExtension Find(string name)
            => Program.Host.Found.Single(extension => extension.Name == name);

        public string AddExporter(string version = "1.2", string source = Exporter)
            => AddGiver("Exporter", Shared, source, version);

        /// <summary>Adds an extension with a shared DLL.</summary>
        /// <returns>The full path of the shared DLL.</returns>
        public string AddGiver(string name, string shared, string source, string version, params string[] references)
        {
            string library = CompileLibrary(name, shared);
            string folder = Program.Extensions.Add(name, source, references: [library, .. references]);

            File.Copy(library, Path.Combine(folder, Path.GetFileName(library)));
            ExtensionFolder.AddToDescription(folder, $"\"version\": \"{version}\", \"shares\": \"{Path.GetFileName(library)}\"");

            return library;
        }

        public void AddUser(string name, string source, bool isOptional = false, bool hasCopy = true)
        {
            string folder = Program.Extensions.Add(name, source, references: _library);

            if (hasCopy)
                File.Copy(_library, Path.Combine(folder, Path.GetFileName(_library)));

            Use(name, "test.Exporter", "1.2", isOptional);
        }

        public void Use(string name, string giver, string version, bool isOptional = false)
            => ExtensionFolder.AddToDescription(Path.Combine(Program.Extensions.Path, name), $$"""
                "uses": [{ "id": "{{giver}}", "version": "{{version}}", "optional": {{(isOptional ? "true" : "false")}} }]
                """);

        public void Dispose()
            => Program.Dispose();

        private static string CompileLibrary(string name, string source)
        {
            string library = Path.Combine(Directory.CreateTempSubdirectory("Library").FullName, name + ".Shared.dll");

            ExtensionFolder.Compile(library, source);

            return library;
        }
    }
}
