using System.IO;
using System.Windows.Threading;
using TestSupport;
using TombLib.GeometryIO;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Services;
using WadTool.Features.Dialogs.ExportModel;
using WadTool.Operations;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.ExportModel;

/// <summary>The window of the export of a whole model, and its way from the animation editor to the file.</summary>
[TestClass]
[DoNotParallelize]
public sealed class ExportModelWindowTests
{
    [TestMethod]
    public void TheSelectedAnimationsAreOfferedFirst_AndAFormatWithoutAnimationsTakesNone()
    {
        Assert.IsTrue(AppLocalization.Instance.LoadLanguage("EN"));

        var wad = WadFixture.Create();
        var moveable = wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)];
        var window = new ExportModelWindowViewModel(wad, moveable, [moveable.Animations[1]], "Keep original TR scale", new LocalizationService());

        Assert.AreEqual(".gltf", window.Extension);
        Assert.AreEqual("Keep original TR scale", window.SelectedScale.Name);
        CollectionAssert.AreEqual(new[] { "Selected animations (1)", "All animations (3)", "No animations" }, window.AnimationChoices.Select(static choice => choice.Title).ToArray());
        Assert.AreSame(moveable.Animations[1], window.GetAnimations().Single());
        StringAssert.Contains(window.Notes, "state changes");

        window.SelectedAnimations = window.AnimationChoices[2];
        Assert.IsFalse(window.Notes.Contains("state changes", StringComparison.Ordinal));

        window.SelectedAnimations = window.AnimationChoices[1];
        window.SelectedFormat = window.Formats.Single(static format => format.Extensions[0] == "obj");
        Assert.IsFalse(window.CanChooseAnimations);
        Assert.AreEqual(0, window.GetAnimations().Count);
        StringAssert.Contains(window.Notes, "no animations");

        var plain = new ExportModelWindowViewModel(wad, wad.Moveables[new WadMoveableId(39)], [], null, new LocalizationService());
        CollectionAssert.AreEqual(new[] { "No animations" }, plain.AnimationChoices.Select(static choice => choice.Title).ToArray());
    }

    [TestMethod]
    public void TheAnimationEditorExportsTheSelectedAnimation()
        => AnimationEditorInWindow.Run(static (editor, _, _) =>
        {
            string folder = Directory.CreateTempSubdirectory("export-model-window").FullName;

            // The result comes back to the thread of the window, as in the program.
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());

            try
            {
                // The dialog opens in the folder of the wad and proposes the name of the moveable.
                editor.Editor.Wad.FileName = Path.Combine(folder, "test.wad2");
                editor.Select(1);

                using var window = new DialogAnswer<ExportModelWindowViewModel>(static dialog => dialog.ConfirmCommand.Execute(null));
                using var file = FileDialogAnswer.WithProposal();

                editor.Files.ExportModelCommand.Execute(null);

                Assert.IsTrue(window.WasAsked && file.WasAsked);
                StaUiThread.Wait(Task.Run(() => SpinWait.SpinUntil(() => File.Exists(Path.Combine(folder, "SKELETON_0.png")), TimeSpan.FromSeconds(20))), TimeSpan.FromSeconds(30));
                CollectionAssert.IsSubsetOf(new[] { "SKELETON.gltf", "SKELETON_0.png" }, Directory.GetFiles(folder).Select(Path.GetFileName).ToArray(), "The model and its textures are written.");
                Assert.AreEqual("Walk", WadAnimationFiles.ReadModelAnimations(Path.Combine(folder, "SKELETON.gltf"), IOSettingsPresets.AnimationSettingsPresets[0].Settings)!.Single().Name);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        });
}
