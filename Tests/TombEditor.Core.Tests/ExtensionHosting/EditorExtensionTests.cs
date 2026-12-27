using Microsoft.Extensions.DependencyInjection;
using TestSupport;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Settings;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Utils;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// What Tomb Editor gives to its extensions beside the services of every program.
/// </summary>
[TestClass]
public sealed class EditorExtensionTests
{
    // The folder has a copy of the library, whose types would not fit if the extension got it.
    [TestMethod]
    public async Task AnExtensionGetsTheServicesOfTheEditor()
    {
        using var folder = new ExtensionFolder();
        using var settings = TombEditorSettingsHost.CreateInMemory();
        var level = new TestLevel();
        string library = typeof(IOpenLevel).Assembly.Location;

        string extension = folder.Add("User", """
            using TombEditor.Extensions;

            public sealed class Entry(IOpenLevel level, ILevelHistory history, ILevelBuilds builds, IExtensionMessages messages) : IExtension
            {
                public void Register(IExtensionRegistration registration)
                    => registration.Add(new ExtensionCommand("Run", "Run", _ => Task.CompletedTask) { Unavailable = () => level.FileName });
            }
            """);
        File.Copy(library, Path.Combine(extension, Path.GetFileName(library)));

        var notifications = new RecordedNotifications();
        using ServiceProvider program = new ServiceCollection()
            .AddSingleton(new ExtensionEnvironment(ExtensionFolder.Program, "Tomb Editor", folder.Path, Path.Combine(folder.Path, "Data"), static () => "en") { ProgramLibrary = typeof(IOpenLevel).Assembly })
            .AddSingleton<IExtensionMessages>(new EditorExtensionMessages(notifications))
            .AddSingleton<IExtensionSettings>(new EditorExtensionSettings(settings.Settings))
            .AddSingleton(ExtensionService.Create<IOpenLevel>(level))
            .AddSingleton(ExtensionService.Create<ILevelHistory>(new NoHistory()))
            .AddSingleton(static provider => ExtensionService.Create<ILevelBuilds>(new LevelBuilds(provider.GetRequiredService<ExtensionNotices>())))
            .AddExtensionHosting()
            .BuildServiceProvider();
        ExtensionHost host = program.GetRequiredService<ExtensionHost>();

        await settings.Settings.SetAsync(ExtensionSettings.TurnedOn, ["test.User"]);
        host.Find();
        await host.StartAsync();

        Assert.AreEqual(0, host.Failures.Count, host.Failures.FirstOrDefault()?.Reason);
        level.FileName = "Another.prj2";
        Assert.AreEqual("Another.prj2", host.Running.Single().Commands.Single().Unavailable!());
    }

    [TestMethod]
    public async Task AnExtensionForBothEditors_RunsItsPartForTombEditor()
    {
        using var folder = new ExtensionFolder();
        using var settings = TombEditorSettingsHost.CreateInMemory();
        string id = folder.AddForBothEditors("Both", SuiteUserData.TombEditor, ExtensionFolder.OneCommand);

        using ServiceProvider program = new ServiceCollection()
            .AddSingleton(new ExtensionEnvironment(SuiteUserData.TombEditor, "Tomb Editor", folder.Path, Path.Combine(folder.Path, "Data"), static () => "en") { ProgramLibrary = typeof(IOpenLevel).Assembly })
            .AddSingleton<IExtensionMessages>(new EditorExtensionMessages(new RecordedNotifications()))
            .AddSingleton<IExtensionSettings>(new EditorExtensionSettings(settings.Settings))
            .AddExtensionHosting()
            .BuildServiceProvider();
        ExtensionHost host = program.GetRequiredService<ExtensionHost>();

        await settings.Settings.SetAsync(ExtensionSettings.TurnedOn, [id]);
        host.Find();
        await host.StartAsync();

        Assert.AreEqual(0, host.Failures.Count, host.Failures.FirstOrDefault()?.Reason);
        Assert.AreEqual("Run", host.Running.Single().Commands.Single().Name);
    }

    [TestMethod]
    public void EveryExtensionHearsOfABuild_AlsoWhenOneFails()
    {
        var notifications = new RecordedNotifications();
        var builds = new LevelBuilds(new(new EditorExtensionMessages(notifications)));
        var level = new BuiltLevel("Level.ten", IsPreview: false);
        BuiltLevel? heard = null;

        builds.Finished += static _ => throw new InvalidOperationException("No disk.");
        builds.Finished += built => heard = built;

        builds.AnnounceFinished(level);

        Assert.AreSame(level, heard);
        Assert.AreEqual(PopupType.Error, notifications.All.Single().Type);
        StringAssert.Contains(notifications.All.Single().Text, "No disk.");
    }

    private sealed class TestLevel : IOpenLevel
    {
        public string? FileName { get; set; }
    }
}
