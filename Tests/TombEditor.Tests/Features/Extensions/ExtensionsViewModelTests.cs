using Microsoft.Extensions.DependencyInjection;
using Moq;
using System.IO;
using TombEditor.ExtensionHosting;
using TombEditor.Settings;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.WPF;
using TombLib.WPF.Services;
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
        Assert.IsFalse(page.NeedsRestart);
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

    private sealed class Rig : IDisposable
    {
        private readonly TombEditorSettingsHost _settingsHost = TombEditorSettingsHost.CreateInMemory();
        private readonly ServiceProvider _program;

        public Rig()
        {
            _program = new ServiceCollection()
                .AddSingleton(new ExtensionEnvironment("TombEditor", "Tomb Editor", Folder, Path.Combine(Folder, "Data"), static () => "en"))
                .AddSingleton(Mock.Of<IExtensionMessages>())
                .AddSingleton<IExtensionSettings>(new EditorExtensionSettings(Settings))
                .AddExtensionHosting()
                .BuildServiceProvider();
        }

        public string Folder { get; } = Directory.CreateTempSubdirectory("TombEditorExtensions").FullName;

        public ISettings Settings => _settingsHost.Settings;

        // The host of the extensions stands for the DLL, because it uses the library of the extensions: the page never runs one.
        public void Add(string name, string details)
        {
            string folder = Directory.CreateDirectory(Path.Combine(Folder, name)).FullName;

            File.Copy(typeof(ExtensionHost).Assembly.Location, Path.Combine(folder, name + ".dll"));
            File.WriteAllText(Path.Combine(folder, ExtensionManifestReader.FileName), $$"""{ "id": "Test.{{name}}", "name": "{{name}}", "version": "1.2", "programs": { "TombEditor": "{{name}}.dll" }, {{details}} }""");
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
