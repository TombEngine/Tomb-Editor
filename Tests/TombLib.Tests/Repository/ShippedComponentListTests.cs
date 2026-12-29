using System.Text;
using TestSupport;
using TombLib.Updates;
using TombLib.WPF.Dialogs.Licenses;

namespace TombLib.Tests.Repository;

/// <summary>
/// The list of the components of other authors, <c>TombLib/TombLib.WPF/Licenses/components.json</c>, is complete in itself, ships with its texts, and <c>ExternalResources.md</c> is written
/// from it. The test project of each program compares the list with the packages of the program (<c>ShippedPackages</c>).
/// </summary>
[TestClass]
public class ShippedComponentListTests
{
    private const string AllPrograms = "All";

    private static readonly string s_sourceFolder = Path.Combine(RepositoryLocator.FindRoot(), "TombLib", "TombLib.WPF", ShippedComponentList.FolderName);

    private static IReadOnlyList<ShippedComponent> Components => ShippedComponentList.Load(s_sourceFolder).Components;

    [TestMethod]
    public void EveryEntryNamesProgramsOfTheSuite()
    {
        string[] programs = [.. SuiteApp.All.Select(static app => Path.GetFileNameWithoutExtension(app.ExecutableName))];

        foreach (ShippedComponent component in Components)
        {
            Assert.IsTrue(component.UsedBy.Count > 0, $"{component.Name} names no program in \"usedBy\".");
            CollectionAssert.IsSubsetOf(component.UsedBy.ToArray(), programs, $"{component.Name} names an unknown program in \"usedBy\".");
        }

        CollectionAssert.AllItemsAreUnique(Components.Select(static component => component.Name).ToArray(), "Two entries have the same name.");
    }

    [TestMethod]
    public void ALicenseHasItsText_AndAnEntryWithoutOneSaysWhereSomebodyLooked()
    {
        foreach (ShippedComponent component in Components)
        {
            Assert.AreEqual(component.License is not null, component.Texts.Count > 0, $"{component.Name} needs either a license with its text, or neither of them.");

            if (component.License is null)
                StringAssert.Contains(component.Note ?? string.Empty, "Looked in: ", $"{component.Name} has no license, so its \"note\" says where somebody looked for one.");
        }
    }

    [TestMethod]
    public void TheTextsAndTheEntriesBelongTogether()
    {
        string[] named = [.. Components.SelectMany(static component => component.Texts).Distinct().Order(StringComparer.Ordinal)];
        string[] files = [.. Directory.GetFiles(s_sourceFolder).Select(static path => Path.GetFileName(path)).Where(static name => name != ShippedComponentList.FileName).Order(StringComparer.Ordinal)];

        CollectionAssert.AreEqual(files, named, "Every text in the folder Licenses is named by an entry of components.json, and every named text is there.");
    }

    [TestMethod]
    public void TheListAndTheTextsAreInTheFolderOfTheProgram()
    {
        foreach (string source in Directory.GetFiles(s_sourceFolder))
        {
            string shipped = Path.Combine(ShippedComponentList.ProgramFolder, Path.GetFileName(source));

            Assert.IsTrue(File.Exists(shipped), $"{shipped} is missing: TombLib.WPF.csproj copies the folder Licenses.");
            CollectionAssert.AreEqual(File.ReadAllBytes(source), File.ReadAllBytes(shipped), shipped);
        }
    }

    [TestMethod]
    public void ThePackageTakesTheFolderWithIt()
    {
        string script = File.ReadAllText(Path.Combine(RepositoryLocator.FindRoot(), "Installer", "Velopack", "Pack-Suite.ps1"));
        string dataFolders = script.Split('\n').Single(static line => line.StartsWith("$dataFolders = ", StringComparison.Ordinal));

        StringAssert.Contains(dataFolders, "'" + ShippedComponentList.FolderName + "'");
        StringAssert.Contains(script, "'" + ShippedComponentList.FolderName + @"\" + ShippedComponentList.FileName + "'", "The script fails when the list is missing.");
    }

    [TestMethod]
    public void AProgramShowsOnlyWhatItUses()
    {
        ShippedComponentList list = ShippedComponentList.Load(s_sourceFolder);

        foreach (SuiteApp app in SuiteApp.All)
        {
            string program = Path.GetFileNameWithoutExtension(app.ExecutableName);
            string[] expected = [.. list.Components.Where(component => component.UsedBy.Contains(program)).Select(static component => component.Name)];
            string[] shown = [.. new ShippedComponentsViewModel(app, s_sourceFolder, static (_, _) => { }).Items.Select(static item => item.Component.Name)];

            CollectionAssert.AreEquivalent(expected, shown, program);
        }

        // One of each kind that only some of the programs have.
        string[] editor = [.. list.GetComponentsOf(SuiteApp.TombEditor).Select(static component => component.Name)];
        string[] wadTool = [.. list.GetComponentsOf(SuiteApp.WadTool).Select(static component => component.Name)];

        CollectionAssert.Contains(editor, "DirectXTexNet");
        CollectionAssert.DoesNotContain(editor, "Lua Language Server");
        CollectionAssert.DoesNotContain(wadTool, "DirectXTexNet");
        CollectionAssert.DoesNotContain(wadTool, "AvalonEdit");
    }

    [TestMethod]
    public void EveryTextOfAnEntryIsInWhatTheWindowReads()
    {
        ShippedComponentList list = ShippedComponentList.Load(s_sourceFolder);

        foreach (ShippedComponent component in list.Components)
        {
            string text = list.ReadText(component);

            foreach (string file in component.Texts)
                StringAssert.Contains(text, File.ReadAllText(Path.Combine(s_sourceFolder, file)), component.Name);
        }
    }

    [TestMethod]
    public void AMissingListLeavesAnEmptyTableThatSaysSo()
    {
        var model = new ShippedComponentsViewModel(SuiteApp.TombEditor, Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")), static (_, _) => { });

        Assert.IsTrue(model.IsUnreadable);
        Assert.AreEqual(0, model.Items.Count);
        Assert.IsFalse(model.ReadLicenseCommand.CanExecute(null));
        Assert.IsFalse(model.OpenWebsiteCommand.CanExecute(null));
    }

    [TestMethod]
    public void TheButtonsFollowTheSelectedRow()
    {
        string? shown = null;
        var model = new ShippedComponentsViewModel(SuiteApp.TombIDE, s_sourceFolder, (_, text) => shown = text);

        model.SelectedItem = model.Items.First(static item => item.Component.License is null && item.Component.Link is null);
        Assert.IsFalse(model.ReadLicenseCommand.CanExecute(null));
        Assert.IsFalse(model.OpenWebsiteCommand.CanExecute(null));

        model.SelectedItem = model.Items.First(static item => item.Component.Name == "NLog");
        Assert.IsTrue(model.OpenWebsiteCommand.CanExecute(null));
        model.ReadLicenseCommand.Execute(null);

        StringAssert.Contains(shown ?? string.Empty, "Jaroslaw Kowalski");
    }

    [TestMethod]
    public void ExternalResourcesIsWrittenFromTheList()
        => Golden.Verify(RepositoryLocator.FindRoot(), "ExternalResources", Write(Components), ".md");

    private static string Write(IReadOnlyList<ShippedComponent> components)
    {
        var text = new StringBuilder();

        text.Append($"""
            # External resources

            The libraries, programs, icons, themes and other parts of other authors that Tomb Editor, WadTool, SoundTool and TombIDE ship.

            This file is written from the list `TombLib/TombLib.WPF/Licenses/components.json`; change the list, not this file. The full texts of
            the licenses lie beside the list and ship in the folder `Licenses` beside the programs, where the About window of each program reads
            them. To write this file again, set `{Golden.UpdateVariable}=1` and run the test `ShippedComponentListTests` of `Tests/TombLib.Tests`.
            "Not stated" means that no source states a license; the last column says where somebody looked.

            """);

        AppendTable(text, components, ShippedComponentKind.Package, "Packages and libraries", "The versions are in the project files and in `Directory.Build.props`.");
        AppendTable(text, components, ShippedComponentKind.Inside, "Native libraries inside the packages", null);
        AppendTable(text, components, ShippedComponentKind.Source, "Code in this repository", null);
        AppendTable(text, components, ShippedComponentKind.Asset, "Icons, themes and other assets", "The color themes are in `TombLib/TombLib.Theming.Wpf/Themes`; each link names the commit that the files were copied from.");
        AppendTable(text, components, ShippedComponentKind.Program, "Programs, engines and controls that ship with TombIDE", "The paths are below `TombIDE/TombIDE/TIDE`; the archives are the engines of new projects, in `Templates/Presets`.");

        return text.ToString();
    }

    private static void AppendTable(StringBuilder text, IReadOnlyList<ShippedComponent> components, ShippedComponentKind kind, string title, string? introduction)
    {
        text.Append("\n## ").Append(title).Append("\n\n");

        if (introduction is not null)
            text.Append(introduction).Append("\n\n");

        text.Append("| Name | License | Copyright | Used by | Notes |\n| --- | --- | --- | --- | --- |\n");

        foreach (ShippedComponent component in components.Where(component => component.Kind == kind))
        {
            string name = component.Link is null ? component.Name : $"[{component.Name}]({component.Link})";
            string programs = component.UsedBy.Count == SuiteApp.All.Count ? AllPrograms : string.Join(", ", component.UsedBy);
            string version = component.Version is null ? string.Empty : " " + component.Version;

            // An address in angle brackets would be an HTML tag.
            string copyright = string.Join("; ", component.Copyright).Replace("<", "\\<").Replace("|", "\\|");

            text.Append($"| {name}{version} | {component.License ?? "Not stated"} | {copyright} | {programs} | {component.Note} |\n");
        }
    }
}
