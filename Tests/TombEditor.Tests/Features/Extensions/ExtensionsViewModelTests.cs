using Microsoft.Extensions.DependencyInjection;
using Moq;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using System.IO.Compression;
using TombEditor.ExtensionHosting;
using TombEditor.Settings;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Wpf.Extensions;

namespace TombEditor.Tests.Features.Extensions;

/// <summary>
/// The page of the extensions in the options: what it lists, what it says about an extension with a problem, and what it stores.
/// </summary>
[TestClass]
public sealed class ExtensionsViewModelTests
{
    [TestMethod]
    public void ThePageListsTheExtensions_AndStoresTheOnesThatAreTurnedOn()
    {
        using var rig = new Rig();
        rig.Add("First", "\"author\": \"Someone\", \"description\": \"Does something.\"");
        rig.Add("Second", "\"author\": \"\"");
        _ = rig.Settings.SetAsync(ExtensionSettings.TurnedOn, ["Test.First", "Test.Absent"]).Result;

        ExtensionsViewModel page = rig.CreatePage();

        CollectionAssert.AreEqual(new[] { ("First", "version 1.2 by Someone", true), ("Second", "version 1.2", false) }, page.Items.Select(static item => (item.Name, item.Details, item.IsTurnedOn)).ToArray());
        Assert.IsFalse(page.IsEmpty);
        CollectionAssert.AreEqual(new[] { "Test.Absent", "Test.First" }, page.GetTurnedOn(rig.Settings.Get(ExtensionSettings.TurnedOn)).ToArray(), "An extension whose folder is away now keeps its place.");
        Assert.IsTrue(page.NeedsRestart, "The first one is turned on and does not run yet.");

        page.Items[0].IsTurnedOn = false;

        CollectionAssert.AreEqual(new[] { "Test.Absent" }, page.GetTurnedOn(rig.Settings.Get(ExtensionSettings.TurnedOn)).ToArray());
        Assert.IsFalse(page.Items.Any(static item => item.HasStatusItem), "None has shown anything in the status bar.");
        CollectionAssert.AreEqual(new[] { "Test.Absent" }, page.GetHiddenStatusItems(["Test.Absent"]).ToArray());
        Assert.IsFalse(page.NeedsRestart);
    }

    [TestMethod]
    public void AnExtensionThatComesWithTheEditor_IsTurnedOn_ButNotRemoved()
    {
        using var rig = new Rig();
        rig.Add("Links", "\"author\": \"Someone\"");
        Directory.CreateDirectory(rig.SuppliedFolder);
        Directory.Move(Path.Combine(rig.Folder, "Links"), Path.Combine(rig.SuppliedFolder, "Links"));

        ExtensionItemViewModel item = rig.CreatePage().Items.Single();

        Assert.AreEqual(("Links", false, true, false), (item.Name, item.IsTurnedOn, item.CanSwitch, item.CanRemove));
    }

    [TestMethod]
    public void AnExtensionWithAProblem_IsListedWithTheReason()
    {
        using var rig = new Rig();
        Directory.CreateDirectory(Path.Combine(rig.Folder, "Broken"));
        File.WriteAllText(Path.Combine(rig.Folder, "Broken", ExtensionManifestReader.FileName), "{");

        ExtensionItemViewModel item = rig.CreatePage().Items.Single();

        Assert.AreEqual("Broken", item.Name);
        Assert.IsTrue(item.HasProblem);
        Assert.IsTrue(item.IsOpen, "The reason is in sight.");
        Assert.IsFalse(item.HasOptionsNote);
        Assert.IsFalse(item.CanSwitch);
    }

    [TestMethod]
    public void AnExtensionThatFailed_LeadsToTheLog_AndTheOthersDoNot()
    {
        using var rig = new Rig();
        rig.Add("First", "\"author\": \"Someone\"");
        rig.Add("Second", "\"author\": \"Someone\"");
        rig.Logs.For("Test.First").Fail("It failed.");
        rig.Logs.For("Test.Second").Error("Its own work failed, which is no failure of the extension.");

        Assert.IsFalse(rig.CreatePage().Items[0].HasLog, "There is no file yet.");

        File.WriteAllText(rig.LogFile, string.Empty);

        CollectionAssert.AreEqual(new[] { true, false }, rig.CreatePage().Items.Select(static item => item.HasLog).ToArray());
    }

    [TestMethod]
    public void Refresh_FindsAnExtensionThatWasAddedMeanwhile()
    {
        using var rig = new Rig();
        ExtensionsViewModel page = rig.CreatePage();

        Assert.IsTrue(page.IsEmpty);

        rig.Add("First", "\"author\": \"Someone\"");
        page.RefreshCommand.Execute(null);

        ExtensionItemViewModel item = page.Items.Single();
        Assert.AreEqual(("First", false, true), (item.Name, item.IsOpen, item.HasOptionsNote));

        item.IsOpen = true;
        rig.Add("Second", "\"author\": \"Someone\"");
        page.RefreshCommand.Execute(null);

        CollectionAssert.AreEqual(new[] { ("First", true), ("Second", false) }, page.Items.Select(static item => (item.Name, item.IsOpen)).ToArray(), "The page keeps what the user opened.");
    }

    [TestMethod]
    public void AnExtensionThatNeedsAnother_SaysWhatKeepsItFromStarting_AsTheSwitchesAreNow()
    {
        using var rig = new Rig();
        rig.Add("Exporter", "\"author\": \"\"");
        rig.Add("Formats", "\"uses\": [{ \"id\": \"Test.Exporter\", \"version\": \"1.2\" }]");
        rig.Add("Report", "\"uses\": [{ \"id\": \"Test.Exporter\", \"version\": \"1.0\", \"optional\": true }]");
        ExtensionsViewModel page = rig.CreatePage();
        (ExtensionItemViewModel exporter, ExtensionItemViewModel formats, ExtensionItemViewModel report) = (page.Items[0], page.Items[1], page.Items[2]);

        Assert.AreEqual("This extension needs Exporter 1.2. Exporter is turned off.", formats.Problem);
        Assert.AreEqual(("This extension can also work with Exporter 1.0. Exporter is turned off.", false), (report.LinksNote, report.HasProblem));
        Assert.IsFalse(page.Items.Any(static item => item.IsOpen || item.HasUsersNote), "Nothing is turned on, so nothing is wrong.");

        formats.IsTurnedOn = true;

        Assert.IsTrue(formats.IsOpen, "The reason is in sight.");
        Assert.AreEqual("These extensions need Exporter and do not start without it: Formats", exporter.UsersNote);
        Assert.IsFalse(page.NeedsRestart, "It would not start.");

        exporter.IsTurnedOn = true;

        Assert.AreEqual((string.Empty, string.Empty, string.Empty), (formats.Problem, report.LinksNote, exporter.UsersNote));
        Assert.IsTrue(page.NeedsRestart);

        exporter.IsOpen = false;
        exporter.IsTurnedOn = false;

        Assert.IsTrue(exporter.HasUsersNote && exporter.IsOpen, "Whoever turns it off sees who needs it.");
        Assert.IsTrue(formats.HasProblem);
    }

    [TestMethod]
    public void ExtensionsThatCanAlsoWorkWithEachOther_BothStart_AndTheOneThatGetsNothingSaysSoWithoutAWarning()
    {
        using var rig = new Rig();
        rig.Add("Exporter", "\"uses\": [{ \"id\": \"Test.Formats\", \"version\": \"1.0\", \"optional\": true }]");
        rig.Add("Formats", "\"uses\": [{ \"id\": \"Test.Exporter\", \"version\": \"1.0\", \"optional\": true }]");
        _ = rig.Settings.SetAsync(ExtensionSettings.TurnedOn, ["Test.Exporter", "Test.Formats"]).Result;

        ExtensionsViewModel page = rig.CreatePage();

        Assert.AreEqual(string.Empty, page.Items[0].LinksNote);
        Assert.AreEqual("This extension can also work with Exporter 1.0. Exporter uses this extension, itself or through others, and has to start after it, so this extension runs without Exporter.", page.Items[1].LinksNote);
        Assert.IsTrue(page.Items.All(static item => item.WillStart && !item.IsOpen));
    }

    [TestMethod]
    [DataRow("\"Test.Absent\", \"version\": \"2.0\"", "This extension needs Test.Absent 2.0. Test.Absent is not installed for Tomb Editor.")]
    [DataRow("\"Test.Exporter\", \"version\": \"1.3\"", "This extension needs Exporter 1.3. The installed version 1.2 is too old.")]
    [DataRow("\"Test.Exporter\", \"version\": \"0.9\"", "This extension needs Exporter 0.9. The installed version 1.2 is too new. Ask the author of this extension for a new version.")]
    [DataRow("\"Test.Broken\", \"version\": \"1.2\"", "This extension needs Broken 1.2. Broken cannot start itself.")]
    [DataRow("\"Test.Partner\", \"version\": \"1.2\"", "These extensions need each other, so none of them can start: Formats, Partner")]
    [DataRow("\"Test.Exporter\", \"version\": \"1.2\" }, { \"id\": \"Test.Second\", \"version\": \"1.2\"", "This extension needs Second 1.2. Second and Exporter each share a file with the name Shared.dll, and this extension can load only one of the two. Ask one of their authors for another name.")]
    public void EachReasonThatKeepsAnExtensionFromUsingAnother_IsSaid(string use, string problem)
    {
        using var rig = new Rig();
        rig.Add("Exporter", "\"shares\": \"Shared.dll\"");
        rig.Add("Second", "\"shares\": \"Shared.dll\"");
        File.WriteAllText(Path.Combine(rig.Folder, "Exporter", "Shared.dll"), string.Empty);
        File.WriteAllText(Path.Combine(rig.Folder, "Second", "Shared.dll"), string.Empty);
        rig.Add("Broken", "\"shares\": \"Absent.dll\"");
        rig.Add("Partner", "\"uses\": [{ \"id\": \"Test.Formats\", \"version\": \"1.2\" }]");
        rig.Add("Formats", $"\"uses\": [{{ \"id\": {use} }}]");
        _ = rig.Settings.SetAsync(ExtensionSettings.TurnedOn, ["Test.Exporter", "Test.Second", "Test.Broken", "Test.Partner", "Test.Formats"]).Result;

        ExtensionItemViewModel item = rig.CreatePage().Items.Single(static item => item.Name == "Formats");

        Assert.AreEqual(problem, item.Problem);
        Assert.IsTrue(item.IsOpen);
    }

    [TestMethod]
    public async Task InstallShowsWhatTheFileHolds_AndWritesNothingBeforeTheAnswer()
    {
        using var rig = new Rig();
        rig.Add("First", "\"author\": \"Someone\"");
        ExtensionsViewModel page = rig.CreatePage();

        await page.InstallCommand.ExecuteAsync(null);
        Assert.AreEqual(0, rig.Boxes.Messages.Count, "The user has picked no file.");

        page.Items.Single().IsTurnedOn = true;
        rig.PickedFile = rig.Pack("Second", "2.0", "Somebody\\nVersion: 9");
        rig.Boxes.Answer = "Cancel";
        await page.InstallCommand.ExecuteAsync(null);

        StringAssert.Contains(rig.Boxes.Messages.Single(), "Second\nVersion: 2.0\nAuthor: Somebody Version: 9\nId: Test.Second\nFor: Tomb Editor, WadTool\n");
        Assert.AreEqual((1, false, false), (page.Items.Count, page.HasError, page.HasNotice));
        Assert.IsFalse(Directory.Exists(Path.Combine(rig.Folder, "Test.Second")));

        rig.Boxes.Answer = "Install";
        await page.InstallCommand.ExecuteAsync(null);

        CollectionAssert.AreEqual(new[] { ("First", true), ("Second", false) }, page.Items.Select(static item => (item.Name, item.IsTurnedOn)).ToArray(), "The switch that is not stored yet stays.");
        Assert.AreEqual("Second 2.0 was installed. It stays turned off until you turn it on.", page.Notice);

        // The file can be moved again.
        File.Delete(rig.PickedFile);
    }

    [TestMethod]
    public async Task WhatCannotBeInstalled_IsSaidOnThePage()
    {
        using var rig = new Rig { PickedFile = Path.GetTempFileName() };
        ExtensionsViewModel page = rig.CreatePage();

        await page.InstallCommand.ExecuteAsync(null);

        StringAssert.StartsWith(page.Error, "The extension was not installed: ");
        Assert.AreEqual((0, true), (rig.Boxes.Messages.Count, page.IsEmpty));

        File.Delete(rig.PickedFile);
        await page.InstallCommand.ExecuteAsync(null);
        Assert.IsTrue(page.HasError);
    }

    [TestMethod]
    public async Task RemoveWaitsForTheNextStart_AndCanBeUndone()
    {
        using var rig = new Rig();
        rig.Add("First", "\"author\": \"Someone\"");
        Directory.CreateDirectory(Path.Combine(rig.Folder, "Data", "Test.First"));
        _ = rig.Settings.SetAsync(ExtensionSettings.TurnedOn, ["Test.First"]).Result;
        ExtensionsViewModel page = rig.CreatePage();

        rig.Boxes.Answer = "Cancel";
        await page.RemoveCommand.ExecuteAsync(page.Items.Single());
        Assert.AreEqual((false, true), (page.Items.Single().HasChange, page.Items.Single().CanRemove));

        rig.Boxes.Answer = "Remove and keep files";
        await page.RemoveCommand.ExecuteAsync(page.Items.Single());
        ExtensionItemViewModel item = page.Items.Single();
        Assert.AreEqual(("This extension is removed at the next start.", false, false, false, true), (item.ChangeNote, item.CanRemove, item.CanSwitch, item.WillStart, page.NeedsRestart));

        await page.UndoChangeCommand.ExecuteAsync(item);
        item = page.Items.Single();
        Assert.AreEqual((false, true, true), (item.HasChange, item.CanSwitch, item.WillStart), "It is turned on as before.");
    }

    [TestMethod]
    public async Task AnExtensionThatEndedTheProgram_SaysSoAndCanBeTriedAgain()
    {
        using var rig = new Rig();
        rig.Add("First", "\"author\": \"Someone\"");
        _ = rig.Settings.SetAsync(ExtensionSettings.TurnedOn, ["Test.First"]).Result;
        string marks = Directory.CreateDirectory(Path.Combine(rig.Folder, ".starts", "TombEditor")).FullName;

        File.WriteAllText(Path.Combine(marks, "1.mark"), "Test.First\n1.2");
        rig.Marks.BlockCrashed();
        ExtensionsViewModel page = rig.CreatePage();
        ExtensionItemViewModel item = page.Items.Single();

        StringAssert.StartsWith(item.Problem, "Tomb Editor ended while this extension started the last time");
        Assert.AreEqual((true, true, false), (item.IsTurnedOn, item.IsOpen, item.WillStart));

        await page.TryAgainCommand.ExecuteAsync(item);
        Assert.AreEqual((false, true, true), (page.Items.Single().HasProblem, page.Items.Single().WillStart, page.NeedsRestart));
    }

    private sealed class AnsweredBoxes : IMessageBoxService
    {
        public List<string> Messages { get; } = [];

        public string Answer { get; set; } = string.Empty;

        public Task<TOutcome> ShowAsync<TOutcome>(string message, string? caption, MessageBoxIcon icon, IReadOnlyList<MessageBoxButton<TOutcome>> buttons, CancellationToken cancellationToken = default)
            where TOutcome : struct
        {
            Messages.Add(message);

            return Task.FromResult(buttons.Single(button => button.Content.ToString() == Answer).Outcome);
        }

        public Task<MessageBoxOutcome> ShowAsync(string message, string? caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<MessageBoxPromptResult> PromptAsync(string message, string? caption, MessageBoxPromptOptions? prompt, MessageBoxIcon icon, CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class Rig : IDisposable
    {
        private readonly TombEditorSettingsHost _settingsHost = TombEditorSettingsHost.CreateInMemory();
        private readonly ServiceProvider _program;

        public Rig()
        {
            _program = new ServiceCollection()
                .AddSingleton(new ExtensionEnvironment("TombEditor", "Tomb Editor", Folder, Path.Combine(Folder, "Data"), static () => "en") { LogFile = LogFile, SuppliedFolder = SuppliedFolder })
                .AddSingleton(Mock.Of<IExtensionMessages>())
                .AddSingleton<IExtensionSettings>(new EditorExtensionSettings(Settings))
                .AddExtensionHosting()
                .AddSingleton(new ExtensionInstallDialogs(Boxes, new LocalizationService(AppLocalization.CreateEnglish()), () => PickedFile))
                .BuildServiceProvider();
        }

        public string Folder { get; } = Directory.CreateTempSubdirectory("TombEditorExtensions").FullName;

        public string SuppliedFolder => Path.Combine(Folder, ".supplied");

        public string LogFile => Path.Combine(Folder, "Log.txt");

        public ExtensionLogs Logs => _program.GetRequiredService<ExtensionLogs>();

        public AnsweredBoxes Boxes { get; } = new();

        public string? PickedFile { get; set; }

        public ExtensionStartMarks Marks => _program.GetRequiredService<ExtensionStartMarks>();

        public ISettings Settings => _settingsHost.Settings;

        // The host of the extensions stands for the DLL, because it uses the library of the extensions: the page never runs one.
        public void Add(string name, string details)
        {
            string folder = Directory.CreateDirectory(Path.Combine(Folder, name)).FullName;

            File.Copy(typeof(ExtensionHost).Assembly.Location, Path.Combine(folder, name + ".dll"));
            File.WriteAllText(Path.Combine(folder, ExtensionManifestReader.FileName), $$"""{ "id": "Test.{{name}}", "name": "{{name}}", "version": "1.2", "programs": { "TombEditor": "{{name}}.dll" }, {{details}} }""");
        }

        public string Pack(string name, string version, string author)
        {
            string file = Path.Combine(Folder, name + "." + ExtensionPackageReader.FileType);

            using ZipArchive archive = ZipFile.Open(file, ZipArchiveMode.Create);
            using (var writer = new StreamWriter(archive.CreateEntry(ExtensionManifestReader.FileName).Open()))
                writer.Write($$"""{ "id": "Test.{{name}}", "name": "{{name}}", "version": "{{version}}", "author": "{{author}}", "programs": { "TombEditor": "{{name}}.dll", "WadTool": "{{name}}.dll" } }""");

            archive.CreateEntryFromFile(typeof(ExtensionHost).Assembly.Location, name + ".dll");

            return file;
        }

        public ExtensionsViewModel CreatePage()
        {
            _program.GetRequiredService<ExtensionHost>().Find();

            return ActivatorUtilities.CreateInstance<ExtensionsViewModel>(_program, new LocalizationService(AppLocalization.CreateEnglish()));
        }

        public void Dispose()
        {
            _program.Dispose();
            _settingsHost.Dispose();
            Directory.Delete(Folder, recursive: true);
        }
    }
}
