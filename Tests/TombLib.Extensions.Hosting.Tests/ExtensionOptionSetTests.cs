using TestSupport;
using WadTool.Tests.Infrastructure;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// An extension that sets its own options: they are saved like those of the user, the extension hears of them once and knows that they are its own, and what is refused changes nothing.
/// </summary>
[TestClass]
public sealed class ExtensionOptionSetTests
{
    private static readonly SwitchOption s_switch = new("switch", "Switch", Default: true);
    private static readonly NumberOption s_number = new("number", "Number", Default: 2.5, Minimum: 0, Maximum: 10) { Decimals = 1 };
    private static readonly TextOption s_text = new("text", "Text");

    // The recipe of the remarks of IExtensionOptions, for an extension that runs in several programs.
    private const string KeepsOneOptionInCommon = """
        public sealed class Entry(IExtensionOptions options, IExtensionFiles files, IProgram program) : IExtension
        {
            private static readonly TextOption s_author = new("author", "Author");

            private readonly System.IO.FileSystemWatcher _watcher = new();
            private string File => System.IO.Path.Combine(files.DataFolder, "author.txt");

            public void Register(IExtensionRegistration registration)
            {
                registration.Add(s_author);
                options.Changed += WriteAsync;
                program.Ready += async notice =>
                {
                    _watcher.Path = files.DataFolder;
                    _watcher.Filter = "author.txt";
                    _watcher.Changed += (_, _) => _ = ReadAsync();
                    _watcher.Created += (_, _) => _ = ReadAsync();
                    _watcher.Renamed += (_, _) => _ = ReadAsync();
                    _watcher.EnableRaisingEvents = true;
                    await ReadAsync();
                };
                program.Ending += _ => { _watcher.Dispose(); return Task.CompletedTask; };
            }

            // The file gets its content at once, so the other program never reads the half of it.
            private Task WriteAsync(OptionsNotice notice)
            {
                if (notice.IsOwn)
                    return Task.CompletedTask;

                string temporary = System.IO.Path.Combine(files.DataFolder, Guid.NewGuid() + ".tmp");
                System.IO.File.WriteAllText(temporary, options.Get(s_author));
                System.IO.File.Move(temporary, File, overwrite: true);

                return Task.CompletedTask;
            }

            private async Task ReadAsync()
            {
                if (System.IO.File.Exists(File))
                    await options.SetAsync(s_author, await System.IO.File.ReadAllTextAsync(File));
            }
        }
        """;

    [TestMethod]
    public async Task OptionsThatAreSetTogether_AreSavedAndToldOnce_AsOwnOnes()
    {
        using var rig = new Rig();
        var heard = new List<(string Names, bool IsOwn, double Number)>();
        rig.Settings.Options = new Dictionary<string, string> { ["Test.Other/number"] = "3" };
        rig.Options.Changed += notice =>
        {
            heard.Add((string.Join(' ', notice.Names.Order()), notice.IsOwn, rig.Options.Get(s_number)));

            return Task.CompletedTask;
        };

        OptionsOutcome outcome = await rig.Options.SetAsync([OptionValue.Create(s_switch, false), OptionValue.Create(s_number, 7.5)]);

        Assert.AreEqual(new OptionsOutcome(OutcomeKind.Done), outcome);
        Assert.AreEqual(("number switch", true, 7.5), heard.Single());
        CollectionAssert.AreEquivalent(new Dictionary<string, string> { ["Test.Other/number"] = "3", ["Test.One/switch"] = "False", ["Test.One/number"] = "7.5" }, rig.Settings.Options.ToDictionary());

        Assert.AreEqual(new OptionsOutcome(OutcomeKind.Unchanged), await rig.Options.SetAsync(s_number, 7.5));
        Assert.AreEqual(1, heard.Count);

        Assert.AreEqual(OutcomeKind.Done, (await rig.Options.SetAsync(s_switch, true)).Kind);
        Assert.AreEqual(("switch", true, 7.5), heard[^1]);
        Assert.IsFalse(rig.Settings.Options.ContainsKey("Test.One/switch"), "A default is not stored.");

        rig.Settings.Options = new Dictionary<string, string>(rig.Settings.Options) { ["Test.One/switch"] = "False" };
        Assert.AreEqual(("switch", false, 7.5), heard[^1], "The user has set it.");
    }

    [TestMethod]
    public async Task WhatTheUserChangesBeforeTheExtensionHears_IsNotItsOwn()
    {
        var dispatcher = new QueueingDispatcher();
        using var rig = new Rig(dispatcher);
        var heard = new List<bool>();
        rig.Options.Changed += notice =>
        {
            heard.Add(notice.IsOwn);

            return Task.CompletedTask;
        };

        _ = await rig.Options.SetAsync(s_number, 7.5);
        rig.Settings.Options = new Dictionary<string, string> { ["Test.One/number"] = "4" };
        dispatcher.RunPosted();
        CollectionAssert.AreEqual(new[] { false }, heard);

        _ = await rig.Options.SetAsync(s_number, 7.5);
        rig.Settings.Options = new Dictionary<string, string>(rig.Settings.Options) { ["Test.One/text"] = "By the user" };
        dispatcher.RunPosted();
        CollectionAssert.AreEqual(new[] { false, false }, heard, "One of the two comes from the user.");

        _ = await rig.Options.SetAsync(s_number, 1.0);
        dispatcher.RunPosted();
        CollectionAssert.AreEqual(new[] { false, false, true }, heard);
    }

    [TestMethod]
    public async Task AValueThatAnOptionCannotHave_AndSettingsThatCannotBeSaved_ChangeNothing()
    {
        using var rig = new Rig();
        int heard = 0;
        rig.Options.Changed += _ =>
        {
            heard++;

            return Task.CompletedTask;
        };

        Assert.ThrowsException<ArgumentException>(() => { _ = rig.Options.SetAsync([OptionValue.Create(s_text, "New"), OptionValue.Create(s_number, 11.0)]); });
        Assert.ThrowsException<ArgumentException>(() => { _ = rig.Options.SetAsync(s_number, double.NaN); });
        Assert.ThrowsException<ArgumentNullException>(() => { _ = rig.Options.SetAsync(s_text, null!); });

        rig.Settings.Failure = new IOException("The disk is full.");
        Assert.AreEqual(new OptionsOutcome(OutcomeKind.Refused) { Reason = "The disk is full.", Refusal = RefusalKind.Failed }, await rig.Options.SetAsync(s_text, "New"));

        Assert.AreEqual((0, 0), (heard, rig.Settings.Options.Count));

        // The value that was not saved is forgotten: the same one from the user is not taken for an own one.
        bool isOwn = true;
        rig.Options.Changed += notice =>
        {
            isOwn = notice.IsOwn;

            return Task.CompletedTask;
        };
        rig.Settings.Options = new Dictionary<string, string> { ["Test.One/text"] = "New" };
        Assert.IsFalse(isOwn);
    }

    [TestMethod]
    [Timeout(60000)]
    public async Task TwoProgramsKeepOneOptionInCommon_ThroughAFileOfTheExtension()
    {
        string data = Directory.CreateTempSubdirectory("ExtensionData").FullName;

        try
        {
            using var first = new ExtensionRig(dataFolder: data);
            using var second = new ExtensionRig(dataFolder: data);
            var writes = 0;

            foreach (ExtensionRig program in new[] { first, second })
            {
                program.Extensions.Add("Shared", KeepsOneOptionInCommon);
                await program.StartAsync("test.Shared");
                program.Get<ExtensionProgram>().AnnounceReady();
                program.Settings.OptionsChanged += () => Interlocked.Increment(ref writes);
            }

            Store(first, "Ada");
            await WaitAsync(second, "Ada");

            Store(second, "Grace");
            await WaitAsync(first, "Grace");

            // Nothing goes back and forth afterwards.
            await Task.Delay(300);
            Assert.AreEqual(4, writes, "Each change is stored once in each program.");
            Assert.AreEqual(0, first.Messages.All.Count + second.Messages.All.Count);

            await first.Get<ExtensionProgram>().EndAsync();
            await second.Get<ExtensionProgram>().EndAsync();
        }
        finally
        {
            Directory.Delete(data, recursive: true);
        }

        static void Store(ExtensionRig program, string author)
            => program.Settings.Options = new Dictionary<string, string> { ["test.Shared/author"] = author };

        static async Task WaitAsync(ExtensionRig program, string author)
        {
            while (program.Settings.Options.GetValueOrDefault("test.Shared/author") != author)
                await Task.Delay(10);
        }
    }

    private sealed class Rig : IDisposable
    {
        private readonly ExtensionRig _program = new();

        public Rig(QueueingDispatcher? dispatcher = null)
            => Options = new ExtensionOptions(_program.Settings, "Test.One", _program.Get<ExtensionNotices>(), dispatcher);

        public IExtensionOptions Options { get; }

        public ExtensionRig.MemorySettings Settings => _program.Settings;

        public void Dispose()
            => _program.Dispose();
    }
}
