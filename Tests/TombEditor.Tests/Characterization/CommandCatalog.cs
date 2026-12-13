using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using TombLib.Input;
using TombLib.Utils;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// The catalog of the commands as a text: names, friendly names and types, the default hotkeys for each keyboard layout, the menu entries of the main window
/// that are bound to a command, and the places in the code that name a command.
/// </summary>
/// <remarks>
/// The main window is not created. The menu is read from <c>TombEditor\MainWindow.xaml</c> (the <c>EditorMenu.Command</c> attached property of each menu item,
/// with the headers of the menu items above it as the path), and the code references are found by a scan of the sources for <c>GetCommand("Name")</c>.
/// Hotkeys are written with the names and the numeric codes of <see cref="EditorKey"/>, never with <see cref="Hotkey.ToString"/>, because that asks the
/// keyboard layout of the machine for the names of the punctuation keys.
/// </remarks>
public static class CommandCatalog
{
    /// <summary>Creates the text of the catalog.</summary>
    public static string Create()
    {
        string repositoryRoot = FindRepositoryRoot();
        var text = new StringBuilder();
        List<CommandObj> commands = CommandHandler.Commands.OrderBy(command => command.Name, StringComparer.Ordinal).ToList();

        text.AppendLine("commands: " + commands.Count);
        text.AppendLine();
        text.AppendLine("# commands (name | type | friendly name | default hotkeys of the QWERTY layout; the other layouts only where they differ)");

        var layouts = Enum.GetValues<KeyboardLayout>().ToDictionary(layout => layout, layout => new HotkeySets(layout));

        foreach (CommandObj command in commands)
        {
            string qwerty = FormatHotkeys(layouts[KeyboardLayout.Qwerty][command.Name]);

            text.AppendLine($"{command.Name} | {command.Type} | {command.FriendlyName} | {(qwerty.Length == 0 ? "-" : qwerty)}");

            foreach (KeyboardLayout layout in Enum.GetValues<KeyboardLayout>().Where(item => item != KeyboardLayout.Qwerty))
            {
                string other = FormatHotkeys(layouts[layout][command.Name]);

                if (other != qwerty)
                    text.AppendLine($"    {layout}: {(other.Length == 0 ? "-" : other)}");
            }
        }

        text.AppendLine();
        text.AppendLine("# menu entries of MainWindow.xaml (menu path > label [command])");

        foreach (string entry in ReadMenu(Path.Combine(repositoryRoot, "TombEditor", "MainWindow.xaml")))
            text.AppendLine(entry);

        text.AppendLine();
        text.AppendLine("# commands that the code names (file: commands), found by a scan of GetCommand(\"Name\") in TombEditor");

        foreach (string entry in ScanSources(Path.Combine(repositoryRoot, "TombEditor")))
            text.AppendLine(entry);

        return text.ToString();
    }

    /// <summary>Writes hotkeys with the names and numeric codes of the keys, which do not depend on the keyboard layout of the machine.</summary>
    public static string FormatHotkeys(IEnumerable<Hotkey> hotkeys)
        => string.Join(", ", hotkeys.Select(hotkey =>
        {
            EditorKey keys = hotkey.Keys;
            EditorKey main = keys & EditorKey.KeyCode;

            return (keys.HasFlag(EditorKey.Control) ? "Ctrl+" : string.Empty) + (keys.HasFlag(EditorKey.Shift) ? "Shift+" : string.Empty)
                + (keys.HasFlag(EditorKey.Alt) ? "Alt+" : string.Empty) + main + "[" + (int)main + "]";
        }));

    private static List<string> ReadMenu(string xamlPath)
    {
        XDocument document = XDocument.Load(xamlPath);
        XNamespace presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XElement? menu = document.Descendants(presentation + "Menu").FirstOrDefault(element => (string?)element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml")) == "mainMenu");
        var entries = new List<string>();

        if (menu is null)
            throw new InvalidOperationException("The menu mainMenu was not found in " + xamlPath + ".");

        void Walk(XElement element, List<string> path)
        {
            foreach (XElement item in element.Elements(presentation + "MenuItem"))
            {
                XAttribute? commandAttribute = item.Attributes().FirstOrDefault(attribute => attribute.Name.LocalName == "EditorMenu.Command");

                if (commandAttribute is not null)
                {
                    CommandObj command = CommandHandler.GetCommand(commandAttribute.Value);
                    string label = command.Type == CommandType.Windows ? command.Name.Replace("Show", string.Empty, StringComparison.Ordinal).SplitCamelcase() : command.FriendlyName;

                    entries.Add($"{string.Join(" > ", path)} > {label} [{command.Name}]");
                }
                else
                {
                    string header = (string?)item.Attribute("Header") ?? "(unnamed)";

                    Walk(item, [.. path, header]);
                }
            }
        }

        Walk(menu, []);
        return entries;
    }

    private static List<string> ScanSources(string folder)
    {
        var reference = new Regex("GetCommand\\(\\s*\"(?<name>[A-Za-z0-9]+)\"", RegexOptions.CultureInvariant);
        var entries = new List<string>();

        foreach (string path in Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories).OrderBy(item => item, StringComparer.Ordinal))
        {
            string relative = Path.GetRelativePath(folder, path).Replace('\\', '/');

            if (relative.StartsWith("obj/", StringComparison.Ordinal) || relative.StartsWith("bin/", StringComparison.Ordinal) || relative == "Command.cs")
                continue;

            string[] names = reference.Matches(File.ReadAllText(path)).Select(match => match.Groups["name"].Value).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();

            if (names.Length > 0)
                entries.Add(relative + ": " + string.Join(", ", names));
        }

        return entries;
    }

    private static string FindRepositoryRoot()
    {
        string? directory = AppContext.BaseDirectory;

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory, "Tomb Editor.sln")))
                return directory;

            directory = Path.GetDirectoryName(directory);
        }

        throw new InvalidOperationException("The repository root was not found above " + AppContext.BaseDirectory + ".");
    }
}
