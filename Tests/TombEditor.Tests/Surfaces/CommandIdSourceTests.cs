using System.IO;
using System.Text.RegularExpressions;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Features.Toolbar;
using TombEditor.Tests.Characterization;

namespace TombEditor.Tests.Surfaces;

/// <summary>
/// Every command id that the sources name exists in the catalog: a typo in the XAML or the code gives an item that never runs and says nothing, so the ids are read from the sources and checked against the legacy
/// table that the host registers (<see cref="LegacyCommandContributor"/>).
/// </summary>
[TestClass]
public partial class CommandIdSourceTests
{
    private static readonly string s_folder = Path.Combine(Golden.RepositoryRoot, "TombEditor");

    [TestMethod]
    public void EveryCommandIdThatTheXamlNames_IsACommand()
    {
        HashSet<string> known = KnownIds();
        var used = new List<(string File, string Id)>();

        foreach (string path in SourceFiles("*.xaml"))
        {
            string text = File.ReadAllText(path);

            foreach (Regex pattern in new[] { MenuCommand(), FollowCommand(), ToolTipCommand(), ToolButtonCommand() })
            {
                foreach (Match match in pattern.Matches(text))
                    used.Add((Path.GetRelativePath(s_folder, path), match.Groups["id"].Value));
            }
        }

        Assert.IsTrue(used.Count(static entry => entry.File == "MainWindow.xaml") >= 150, "The main window names its menu commands in the XAML.");
        Assert.IsTrue(used.Count(static entry => entry.File.EndsWith(".xaml", StringComparison.Ordinal) && entry.File != "MainWindow.xaml") >= 30, "The panels name their tool tip commands in the XAML.");

        string[] missing = [.. used.Where(entry => !known.Contains(entry.Id)).Select(static entry => $"{entry.File}: {entry.Id}")];

        Assert.AreEqual(0, missing.Length, "Ids that no command has:\n" + string.Join("\n", missing));
    }

    [TestMethod]
    public void EveryCommandIdThatTheCodeNames_IsACommand()
    {
        HashSet<string> known = KnownIds();
        var used = new List<(string File, string Id)>();

        foreach (string path in SourceFiles("*.cs"))
        {
            string relative = Path.GetRelativePath(s_folder, path);

            if (relative == "Command.cs")
                continue;

            string text = File.ReadAllText(path);

            foreach (Regex pattern in new[] { GetCommandCall(), SetCommandCall(), BindCall() })
            {
                foreach (Match match in pattern.Matches(text))
                    used.Add((relative, match.Groups["id"].Value));
            }
        }

        Assert.IsTrue(used.Count >= 40, "The view models and the context menus name their commands.");

        string[] missing = [.. used.Where(entry => !known.Contains(entry.Id)).Select(static entry => $"{entry.File}: {entry.Id}")];

        Assert.AreEqual(0, missing.Length, "Ids that no command has:\n" + string.Join("\n", missing));
    }

    [TestMethod]
    public void EveryCommandThatTheToolbarAndTheRulesName_IsACommand_AndEveryToggleHasACheckedRule()
    {
        HashSet<string> known = KnownIds();
        var states = new LegacyCommandStates(new TombEditor.Composition.EditorAccessor(static () => null), new TestClipboard());

        foreach (ToolbarButtonSpec spec in ToolbarButtonRegistry.Specs.Where(static spec => spec.Kind != ToolbarButtonKind.DrawObjectsMenu))
        {
            Assert.IsTrue(known.Contains(spec.Command), spec.Token + " names " + spec.Command);
            Assert.AreEqual(spec.Kind == ToolbarButtonKind.Toggle, states.IsCheckable(spec.Command), spec.Token + ": a toggle button has a checked rule, and a plain button has none.");
        }

        foreach (var (command, _) in ToolbarButtonRegistry.DrawObjectsItems)
        {
            Assert.IsTrue(known.Contains(command), command);
            Assert.IsTrue(states.IsCheckable(command), command + " is a toggle of the dropdown.");
        }

        foreach (string command in states.StatefulCommands)
            Assert.IsTrue(known.Contains(command), "The rules name " + command);

        foreach (string command in states.PanelCommands)
            Assert.AreEqual(CommandType.Windows, CommandHandler.GetCommand(command).Type, command + " is a panel of the Window menu.");

        // A panel command that the Window menu gains must get its check mark from the rules too: the menu and the list of the rules name the same panels.
        string[] windowItems =
        [
            .. MenuCommand().Matches(File.ReadAllText(Path.Combine(s_folder, "MainWindow.xaml"))).Select(static match => match.Groups["id"].Value)
                .Where(static id => CommandHandler.GetCommand(id).Type == CommandType.Windows && id.StartsWith("Show", StringComparison.Ordinal))
        ];

        CollectionAssert.AreEquivalent(windowItems, states.PanelCommands.ToArray());
    }

    private static HashSet<string> KnownIds()
        => [.. CommandHandler.Commands.Select(static command => command.Name)];

    private static IEnumerable<string> SourceFiles(string pattern)
        => Directory.EnumerateFiles(s_folder, pattern, SearchOption.AllDirectories)
            .Where(static path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .OrderBy(static path => path, StringComparer.Ordinal);

    [GeneratedRegex("EditorMenu\\.Command=\"(?<id>[A-Za-z0-9]+)\"")]
    private static partial Regex MenuCommand();

    [GeneratedRegex("EditorMenu\\.FollowCommand=\"(?<id>[A-Za-z0-9]+)\"")]
    private static partial Regex FollowCommand();

    [GeneratedRegex("CommandToolTip\\s+(?<id>[A-Za-z0-9]+)")]
    private static partial Regex ToolTipCommand();

    [GeneratedRegex("EditorToolButton\\.Command=\"(?<id>[A-Za-z0-9]+)\"")]
    private static partial Regex ToolButtonCommand();

    [GeneratedRegex("GetCommand\\(\\s*\"(?<id>[A-Za-z0-9]+)\"")]
    private static partial Regex GetCommandCall();

    [GeneratedRegex("EditorMenu\\.SetCommand\\([^,]+,\\s*\"(?<id>[A-Za-z0-9]+)\"")]
    private static partial Regex SetCommandCall();

    [GeneratedRegex("EditorMenu\\.BindShortcut\\([^,]+,\\s*\"(?<id>[A-Za-z0-9]+)\"\\s*\\)")]
    private static partial Regex BindCall();

    private sealed class TestClipboard : IClipboardQuery
    {
        public bool CanPaste(bool roomMode, bool includeSectors)
            => false;
    }
}
