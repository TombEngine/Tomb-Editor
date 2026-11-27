using System.Windows;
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

        RunSta(() =>
        {
            Localizer.Instance.LoadLanguage("en");

            var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

            application.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/DarkUI.WPF;component/Generic.xaml") });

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

    private static void RunSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
            throw new AssertFailedException(failure.ToString(), failure);
    }
}
