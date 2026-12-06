using TestSupport;
using TombEditor.Features.Dialogs;
using TombLib.WPF;
using TombLib.WPF.Dialogs;

namespace TombEditor.Tests;

[TestClass]
[DoNotParallelize]
public class DialogViewTests
{
    [TestMethod]
    public void EveryDialogViewModelHasARegisteredView()
    {
        var catalog = new DialogCatalog();

        EditorDialogs.Register(catalog);

        string[] unregistered =
        [
            .. typeof(Editor).Assembly.GetTypes()
                .Where(type => !type.IsAbstract && type.IsSubclassOf(typeof(DialogViewModel)) && !catalog.Locator.CanLocate(type))
                .Select(type => type.FullName!)
        ];

        Assert.AreEqual(0, unregistered.Length, "No dialog view is registered for: " + string.Join(", ", unregistered));
    }

    // These views embed a texture map that reads the running editor, which a unit test has not started.
    private static readonly HashSet<string> s_viewsThatNeedTheEditor = ["BumpMapsWindow", "FootStepSoundsWindow", "TextureRemapWindow"];

    [TestMethod]
    public void EveryDialogViewLoadsItsXaml()
    {
        var failures = new List<string>();

        WpfTestHost.Run(() =>
        {
            Localizer.Instance.LoadLanguage("en");

            DarkUiTestApplication.Install(WpfTestHost.Application);

            foreach (var type in typeof(Editor).Assembly.GetTypes().Where(type => !type.IsAbstract && type.IsSubclassOf(typeof(DialogView)) && !s_viewsThatNeedTheEditor.Contains(type.Name)))
            {
                try
                {
                    Assert.IsNotNull(Activator.CreateInstance(type));
                }
                catch (Exception exception)
                {
                    failures.Add(type.Name + ": " + exception.GetBaseException().Message);
                }
            }
        });

        Assert.AreEqual(0, failures.Count, string.Join("; ", failures));
    }
}
