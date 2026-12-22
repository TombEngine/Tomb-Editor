using DarkUI.WPF.Behaviors;
using DarkUI.WPF.CustomControls;
using Microsoft.Xaml.Behaviors;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using TestSupport;
using TombEditor.Features.Dialogs;
using TombEditor.Features.Dialogs.KeyboardLayout;
using TombEditor.Features.Dialogs.QuickItemGroup;
using TombEditor.Features.Dialogs.SoundSource;
using TombEditor.Features.Dialogs.Static;
using TombEditor.Features.Dialogs.Trigger;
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

        EditorDialogCatalog.Register(catalog);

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

        StaUiThread.Run(() =>
        {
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

    [TestMethod]
    public void TheKeyboardLayoutSearchIsASearchBoxThatSubmitsTheSearchAndKeepsEscapeForTheDialog()
        => StaUiThread.Run(() =>
        {
            var window = new KeyboardLayoutWindow();
            var search = Descendants(window).OfType<SearchBox>().Single();

            Assert.AreEqual("SearchCommand", BindingOperations.GetBinding(search, SearchBox.SubmitCommandProperty)?.Path.Path, "Enter runs the search, as the key binding did.");
            Assert.IsFalse(search.ClearsOnEscape, "Escape was never the clear of this box, so it stays with the dialog.");

            Binding? text = BindingOperations.GetBinding(search, TextBox.TextProperty);

            Assert.AreEqual("SearchText", text?.Path.Path);
            Assert.AreEqual(UpdateSourceTrigger.PropertyChanged, text?.UpdateSourceTrigger);
        });

    [TestMethod]
    public void EnterConfirmsTheTriggerAndTheSoundSourceDialog()
        => StaUiThread.Run(() =>
        {
            foreach (DialogView view in new DialogView[] { new TriggerWindow(), new SoundSourceWindow() })
            {
                Button confirm = Descendants(view).OfType<Button>().Single(button => button.IsDefault);

                Assert.AreEqual("ConfirmCommand", BindingOperations.GetBinding(confirm, Button.CommandProperty)?.Path.Path, view.GetType().Name);
            }
        });

    [TestMethod]
    public void TheDialogsWithOneThingToTypeOrPickGiveItTheFocus()
        => StaUiThread.Run(() =>
        {
            Assert.AreEqual("SearchText", BindingOperations.GetBinding(FocusedOnLoad<TextBox>(new SoundSourceWindow()), TextBox.TextProperty)?.Path.Path);
            Assert.AreEqual("OcbText", BindingOperations.GetBinding(FocusedOnLoad<TextBox>(new StaticWindow()), TextBox.TextProperty)?.Path.Path);
            FocusedOnLoad<SearchableComboBox>(new QuickItemGroupWindow());
        });

    private static T FocusedOnLoad<T>(DialogView view) where T : FrameworkElement
        => Descendants(view).OfType<T>().Single(element => Interaction.GetBehaviors(element).OfType<FocusOnLoadBehavior>().Any());

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            yield return child;

            foreach (var descendant in Descendants(child))
                yield return descendant;
        }
    }
}
