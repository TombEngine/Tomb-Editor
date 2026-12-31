using System.IO;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Extensions;
using TombLib.Extensions;
using TombLib.Extensions.Wpf;

namespace TombEditor.Tests.Features.Extensions;

/// <summary>
/// The example in the documentation of <see cref="IExtensionPanels"/>, which authors copy: it compiles, and the notes of a level never get into the file of another one.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class PanelExampleTests
{
    [TestMethod]
    [Timeout(120000)]
    public void TheNotesFollowTheirLevel() => StaUiThread.Run(static () =>
    {
        using var folder = new ExtensionFolder();
        var level = new FakeLevel(folder.Path);
        using var closed = new CancellationTokenSource();
        TextBox text = MakeNotes(folder, level, closed.Token);

        // A level without notes gets no file.
        level.Save("empty");
        Assert.IsNull(level.ReadNotes("empty"));
        level.Open(null);

        // A new level has no file yet.
        text.Text = "First";
        level.Save("a");
        Assert.AreEqual("First", level.ReadNotes("a"));
        text.Text = "Of A";
        Assert.AreEqual("Of A", level.ReadNotes("a"), "Each change is saved.");
        text.Clear();
        Assert.AreEqual(string.Empty, level.ReadNotes("a"), "The user has deleted the notes.");

        // The other level is open a moment before the extension hears of it, and the user goes on typing.
        level.FileName = level.GetFile("b");
        text.Text = "Of A, typed late";
        level.Open("b");
        Assert.AreEqual(string.Empty, text.Text);
        Assert.IsNull(level.ReadNotes("b"), "Nothing is written before there is a note.");
        Assert.AreEqual("Of A, typed late", level.ReadNotes("a"));
        Assert.IsFalse(text.CanUndo, "An undo does not bring the notes of the other level back.");
        text.Text = "Of B";

        level.Save("c");
        text.Text = "Of C";
        level.Save("c");
        Assert.AreEqual("Of A, typed late, Of B, Of C", string.Join(", ", new[] { "a", "b", "c" }.Select(level.ReadNotes)));

        level.Open("a");
        Assert.AreEqual("Of A, typed late", text.Text);
        level.Open(null);
        Assert.AreEqual(string.Empty, text.Text);
        text.Text = "Of a new one";
        Assert.AreEqual("Of A, typed late, Of B, Of C", string.Join(", ", new[] { "a", "b", "c" }.Select(level.ReadNotes)));

        // Notes that cannot be read are not replaced, neither by those of the level before nor by new ones.
        using (File.Open(Path.ChangeExtension(level.GetFile("b"), ".notes.txt"), FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.ThrowsException<IOException>(() => level.Open("b"));

        Assert.AreEqual((string.Empty, false), (text.Text, text.IsEnabled));
        level.Save("b");
        Assert.AreEqual("Of B", level.ReadNotes("b"));
        level.Open("b");
        Assert.AreEqual(("Of B", true), (text.Text, text.IsEnabled));
        level.Open(null);
        text.Text = "Of a new one";

        closed.Cancel();
        level.Open("b");
        Assert.AreEqual("Of a new one", text.Text, "It hears nothing more once it was thrown away.");
    });

    private static TextBox MakeNotes(ExtensionFolder folder, FakeLevel level, CancellationToken cancellationToken)
    {
        string documentation = File.ReadAllText(Path.Combine(Golden.RepositoryRoot, "TombLib", "TombLib.Extensions.Wpf", "IExtensionPanels.cs"));
        string code = Regex.Match(documentation, @"/// <code>\r?\n(.*?)/// </code>", RegexOptions.Singleline).Groups[1].Value;
        string file = Path.Combine(folder.Path, "LevelNotes.dll");

        ExtensionFolder.Compile(
            file,
            """
            using System; using System.IO; using System.Threading; using System.Threading.Tasks; using System.Windows; using System.Windows.Controls;
            using TombEditor.Extensions; using TombLib.Extensions; using TombLib.Extensions.Wpf;
            #pragma warning disable TESUITE005
            #nullable enable

            """ + WebUtility.HtmlDecode(Regex.Replace(code, "^/// ?", string.Empty, RegexOptions.Multiline)),
            typeof(ExtensionPanel).Assembly.Location,
            typeof(IOpenLevel).Assembly.Location);

        var panels = new FakePanels();
        var extension = (IExtension)Activator.CreateInstance(Assembly.LoadFrom(file).GetType("LevelNotes")!, panels, level)!;

        extension.Register(null!);

        return (TextBox)panels.Added.Single().Create(new PanelPlace { CancellationToken = cancellationToken });
    }

    private sealed class FakePanels : IExtensionPanels
    {
        public List<ExtensionPanel> Added { get; } = [];

        public void Add(ExtensionPanel panel)
            => Added.Add(panel);

        public Task<ShowOutcome> ShowAsync(string name, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<ShowOutcome> HideAsync(string name, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public bool IsShown(string name)
            => throw new NotSupportedException();
    }

    private sealed class FakeLevel(string folder) : IOpenLevel
    {
        public event Func<LevelNotice, Task>? Opened;

        public event Func<LevelNotice, Task>? Changed { add { } remove { } }

        public event Func<LevelNotice, Task>? Saved;

        public string? FileName { get; set; }

        public long Revision => 0;

        public string GetFile(string name)
            => Path.Combine(folder, name + ".prj2");

        public string? ReadNotes(string name)
            => Path.ChangeExtension(GetFile(name), ".notes.txt") is var file && File.Exists(file) ? File.ReadAllText(file) : null;

        public void Open(string? name)
        {
            FileName = name is null ? null : GetFile(name);
            Opened?.Invoke(new LevelNotice(0));
        }

        public void Save(string name)
        {
            FileName = GetFile(name);
            Saved?.Invoke(new LevelNotice(0));
        }

        public Task<LevelFileState?> ReadFileStateAsync(CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<bool> IsOpenElsewhereAsync(string path, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<LevelContent?> ReadAsync(CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<LevelObjects?> ReadObjectsAsync(IReadOnlyCollection<ObjectId> objects, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<LevelChanges?> GetChangesSinceAsync(long revision, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<RoomSectors?> ReadSectorsAsync(RoomId room, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<DrawnRoom?> ReadDrawnAsync(RoomId room, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
