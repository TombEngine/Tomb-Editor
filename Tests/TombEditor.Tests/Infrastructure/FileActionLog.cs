using Microsoft.Extensions.DependencyInjection;
using Moq;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Features.Dialogs;
using TombEditor.Settings;
using TombLib.GeometryIO;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Services.Abstract;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// The golden of a test that runs actions with files, each on a level and a folder of its own (<see cref="FileActionScenario"/>). It holds, in the order in which they happened, the events, the questions and their
/// answers (<see cref="DialogAnswers"/>), and then the resources of the level, its state and what the action did to the files.
/// </summary>
/// <param name="folder">The folder of the tests; its goldens are in the folder <c>Goldens</c> there.</param>
/// <param name="name">The name of the golden, which is the name of the test.</param>
internal sealed class FileActionLog(string folder, [CallerMemberName] string name = "")
{
    private readonly StringBuilder _text = new();

    /// <summary>Runs an action.</summary>
    /// <param name="title">What the action does.</param>
    /// <param name="answers">The answers to the questions of the action (<see cref="DialogAnswers"/>).</param>
    /// <param name="prepare">What is done to the level and the folder before.</param>
    /// <param name="action">The action; what it returns is written too, unless it is <see langword="null"/>.</param>
    public void Write(string title, string[] answers, Action<FileActionScenario> prepare, Func<FileActionScenario, object?> action)
    {
        using var services = new DialogServiceScope();
        using ServiceProvider provider = new ServiceCollection()
            .AddDialogHost(EditorDialogCatalog.Register)
            .AddSingleton<ILocalizationService>(static _ => new LocalizationService())
            .AddSingleton(services.Messages)
            .AddSingleton(Mock.Of<ICustomGeometrySettingsPresetIOService>(static presets => presets.LoadPresets(It.IsAny<string>()) == new GeometryPresetsLoadResult(Array.Empty<IOGeometrySettingsPreset>(), null, false)))
            .BuildServiceProvider();

        ServiceLocator.Configure(provider);

        // A window that another test created and never showed cannot own the boxes.
        if (Application.Current is { } application && application.CheckAccess())
            application.MainWindow = null;

        using var scenario = new FileActionScenario();
        Workspace workspace = scenario.Workspace;
        List<string> lines = [];

        prepare(scenario);

        Dictionary<string, string> before = scenario.DescribeFiles();
        int steps = workspace.Undo.Bridge.History.UndoDescriptions.Count;

        using (var dialogs = new DialogAnswers(answers, line => Add(lines, line)))
        {
            HeardMessages.Write(workspace, () =>
            {
                object? result = action(scenario);

                if (result is not null)
                    Add(lines, "returns " + Convert.ToString(result, CultureInfo.InvariantCulture));

                scenario.WaitForPendingChange();
            }, line => Add(lines, line));

            foreach (string answer in dialogs.Left)
                lines.Add($"nobody asked for the answer {answer}");
        }

        lines.AddRange(scenario.DescribeLevel(workspace.Undo.Bridge.History.UndoDescriptions.Count - steps));

        Dictionary<string, string> after = scenario.DescribeFiles();

        IEnumerable<string> changes = before.Keys.Union(after.Keys)
            .Order(StringComparer.Ordinal)
            .Where(file => before.GetValueOrDefault(file) != after.GetValueOrDefault(file))
            .Select(file => $"file {WithoutCatalogName(file)} {(!before.ContainsKey(file) ? "made" : !after.ContainsKey(file) ? "deleted" : "changed")}");

        lines.AddRange(changes.Distinct());

        _text.Append("== ").AppendLine(title);

        foreach (string line in lines)
            _text.Append("  ").AppendLine(scenario.WithoutFolder(line));
    }

    /// <summary>Compares what was written with the golden.</summary>
    public void Verify()
        => Golden.Verify(Path.Combine(Golden.RepositoryRoot, "Tests", "TombEditor.Tests", folder, "Goldens"), name, _text.ToString());

    // The build copies the node catalogs of the editor, of which a new one is no change of the build.
    private static string WithoutCatalogName(string file)
        => file.Contains("NodeCatalogs", StringComparison.Ordinal) ? Path.Combine(Path.GetDirectoryName(file) ?? string.Empty, "*") : file;

    // A resource is loaded in the background, which tells its events there.
    private static void Add(List<string> lines, string line)
    {
        lock (lines)
            lines.Add(line);
    }
}

/// <summary>An editor with a level of one room, and an empty folder for the files of a test, which is deleted with the scenario.</summary>
internal sealed class FileActionScenario : IDisposable
{
    public FileActionScenario()
    {
        Folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "te-files-" + Guid.NewGuid().ToString("N"))).FullName;
        Workspace = new Workspace(TestSettings.Quiet(), Level.CreateSimpleLevel(TRVersion.Game.TombEngine), new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
    }

    // Files that another program has open.
    private readonly List<FileStream> _held = [];

    public Workspace Workspace { get; }

    public string Folder { get; }

    public LevelSettings Settings => Workspace.Level.Settings;

    /// <summary>Gives the full path of a file of the folder, whether it exists or not.</summary>
    /// <param name="name">The path within the folder.</param>
    public string PathOf(string name) => Path.Combine(Folder, name);

    /// <summary>Writes a wad without content.</summary>
    /// <param name="name">The path within the folder.</param>
    /// <param name="game">The game version of the wad.</param>
    /// <returns>The full path.</returns>
    public string CreateWad(string name, TRVersion.Game game = TRVersion.Game.TombEngine)
    {
        Wad2Writer.SaveToFile(new Wad2 { GameVersion = game }, PathOf(name));
        return PathOf(name);
    }

    /// <summary>Writes a sound catalog with one sound.</summary>
    /// <param name="name">The path within the folder.</param>
    /// <returns>The full path.</returns>
    public string CreateSounds(string name)
    {
        WadSounds.SaveToXml(PathOf(name), new WadSounds([new WadSoundInfo(300) { Name = "SOUND" }]));
        return PathOf(name);
    }

    /// <summary>Writes an image.</summary>
    /// <param name="name">The path within the folder.</param>
    /// <returns>The full path.</returns>
    public string CreateImage(string name)
    {
        ImageC.CreateNew(64, 64).SaveToFile(PathOf(name));
        return PathOf(name);
    }

    /// <summary>Writes a model of one triangle, with the material beside it.</summary>
    /// <param name="name">The path within the folder.</param>
    /// <returns>The full path.</returns>
    public string CreateModel(string name)
    {
        CreateImage(Path.ChangeExtension(name, ".png"));
        CreateText(Path.ChangeExtension(name, ".mtl"), $"newmtl Stone\nmap_Kd {Path.GetFileNameWithoutExtension(name)}.png\n");
        return CreateText(name, $"mtllib {Path.GetFileNameWithoutExtension(name)}.mtl\no Triangle\nusemtl Stone\nv 0 0 0\nv 256 0 0\nv 0 256 0\nvt 0 0\nvt 1 0\nvt 0 1\nf 1/1 2/2 3/3\n");
    }

    /// <summary>Writes a text, which is no valid file of any resource.</summary>
    /// <param name="name">The path within the folder.</param>
    /// <param name="text">The text.</param>
    /// <returns>The full path.</returns>
    public string CreateText(string name, string text = "not a resource")
    {
        File.WriteAllText(PathOf(name), text);
        return PathOf(name);
    }

    /// <summary>Writes a level.</summary>
    /// <param name="name">The path within the folder.</param>
    /// <param name="change">What is done to the level before.</param>
    /// <returns>The full path.</returns>
    public string CreateLevel(string name, Action<Level>? change = null)
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);

        level.Rooms[0].Name = Path.GetFileNameWithoutExtension(name);
        change?.Invoke(level);
        Prj2Writer.SaveToPrj2(PathOf(name), level);
        return PathOf(name);
    }

    /// <summary>Keeps a file open for reading until the scenario ends, so that nothing can replace it.</summary>
    /// <param name="name">The path within the folder.</param>
    public void Hold(string name)
        => _held.Add(new FileStream(PathOf(name), FileMode.Open, FileAccess.Read, FileShare.Read));

    /// <summary>Takes the folder, the folder of the repository and the random names of temporary files out of a text, so that a golden can hold it.</summary>
    /// <param name="text">The text.</param>
    public string WithoutFolder(string text)
    {
        text = text.Replace(Folder, "<folder>", StringComparison.OrdinalIgnoreCase).Replace(Golden.RepositoryRoot, "<repository>", StringComparison.OrdinalIgnoreCase);

        return Regex.Replace(text, @"\.[0-9a-f]{32}\.tmp", ".<name>.tmp");
    }

    /// <summary>Waits until a change of the resources that runs in the background has ended.</summary>
    public void WaitForPendingChange()
    {
        long deadline = Environment.TickCount64 + 30_000;

        ShownView.Pump();

        while (Workspace.Undo.CurrentBlockReason is not null)
        {
            Assert.IsTrue(Environment.TickCount64 < deadline, "The change of the resources did not end.");
            Thread.Sleep(5);
            ShownView.Pump();
        }
    }

    /// <summary>Describes the resources and the state of the level.</summary>
    /// <param name="steps">The number of undo steps that the action made.</param>
    public IEnumerable<string> DescribeLevel(int steps)
    {
        yield return $"level '{Settings.LevelFilePath}' {Settings.GameVersion} to '{Path.GetFileName(Settings.GameLevelFilePath)}' first room '{Workspace.Level.Rooms[0].Name}' unsaved {Workspace.Document.HasUnsavedChanges} undo steps {steps}";

        yield return $"recent files [{string.Join(", ", Workspace.Settings.Get(UiStateSettings.RecentLevelFiles))}]";

        IEnumerable<IReloadableResource> resources = [.. Settings.Wads, .. Settings.SoundCatalogs, .. Settings.Textures, .. Settings.ImportedGeometries];

        foreach (IReloadableResource resource in resources)
            yield return $"{resource.ResourceType} '{resource.GetPath()}' {(resource.LoadException is null ? "loaded" : resource.LoadException.GetType().Name)}";
    }

    /// <summary>Describes the files of the folder: the content of each by its path.</summary>
    public Dictionary<string, string> DescribeFiles()
        => Directory.EnumerateFiles(Folder, "*", SearchOption.AllDirectories)
            .ToDictionary(file => Path.GetRelativePath(Folder, file), static file => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))));

    public void Dispose()
    {
        Workspace.Dispose();
        _held.ForEach(static file => file.Dispose());

        try
        {
            Directory.Delete(Folder, true);
        }
        catch (IOException)
        {
            // A file that is still open in the test host is left behind in the temporary folder.
        }
    }
}
