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
/// The node catalogs in the folder of an extension: the editor takes those of the extensions that run, and a batch build those that are turned on without starting them.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ExtensionNodeCatalogsTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task OnlyTheCatalogsOfExtensionsThatAreOnCount(bool isBatchBuild)
    {
        using var folder = new ExtensionFolder();
        using var settings = TombEditorSettingsHost.CreateInMemory();

        using ServiceProvider program = new ServiceCollection()
            .AddSingleton(new ExtensionEnvironment(ExtensionFolder.Program, "Tomb Editor", folder.Path, Path.Combine(folder.Path, "Data"), static () => "en") { ProgramLibrary = typeof(IOpenLevel).Assembly })
            .AddSingleton<IExtensionMessages>(new EditorExtensionMessages(new RecordedNotifications()))
            .AddSingleton<IExtensionSettings>(new EditorExtensionSettings(settings.Settings))
            .AddExtensionHosting()
            .BuildServiceProvider();
        ExtensionHost host = program.GetRequiredService<ExtensionHost>();
        var catalogs = new ExtensionNodeCatalogs(host);
        string on = AddCatalog(folder.Add("On", ExtensionFolder.OneCommand), "OnlyInTheTestOn");
        string off = AddCatalog(folder.Add("Off", ExtensionFolder.OneCommand), "OnlyInTheTestOff");

        await settings.Settings.SetAsync(ExtensionSettings.TurnedOn, ["test.On"]);

        try
        {
            if (isBatchBuild)
            {
                catalogs.AddTurnedOn();
            }
            else
            {
                host.Find();
                await host.StartAsync();
                catalogs.AddRunning();
            }

            Assert.AreEqual(isBatchBuild ? 0 : 1, host.Running.Count);
            CollectionAssert.AreEqual(new[] { "OnlyInTheTestOn" }, ScriptingUtils.NodeFunctions.Select(static function => function.Signature).Where(static name => name.StartsWith("OnlyInTheTest")).ToArray());

            NodeFunctionInfo function = EventSetValues.Read(ScriptingUtils.NodeFunctions.Single(static function => function.Signature == "OnlyInTheTestOn"));

            Assert.AreEqual(("Open", "Doors", true), (function.Title, function.Section, function.IsCondition));
            Assert.AreEqual(new NodeArgumentInfo("door", "Numerical", "3") { Choices = function.Arguments[0].Choices, Description = "Which one" }, function.Arguments.Single());
            CollectionAssert.AreEqual(new[] { "1", "9" }, function.Arguments[0].Choices.ToArray());
            CollectionAssert.AreEqual(new[] { "OnLoop" }, function.Events.ToArray());
        }
        finally
        {
            ScriptingUtils.RemoveNodeCatalogs("test.On", on);
            ScriptingUtils.RemoveNodeCatalogs("test.Off", off);
        }
    }

    private static string AddCatalog(string extension, string function)
    {
        string folder = Directory.CreateDirectory(Path.Combine(extension, ExtensionNodeCatalogs.FolderName)).FullName;

        File.WriteAllText(Path.Combine(folder, "Doors.lua"), $"""
            -- !Name "Open"
            -- !Section "Doors"
            -- !Conditional "True"
            -- !Supported "OnLoop"
            -- !Arguments "Numerical, Which one, [ 1 | 9 ], [open brace]3[close brace]"

            LevelFuncs.Engine.Node.{function} = function(door)
            end

            """.Replace("[open brace]", "{").Replace("[close brace]", "}"));

        return folder;
    }
}
