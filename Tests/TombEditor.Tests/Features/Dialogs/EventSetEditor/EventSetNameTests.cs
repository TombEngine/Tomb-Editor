using TestSupport;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Features.Dialogs.EventSetEditor;

/// <summary>Nodes and the engine find an event set by its name, so a new set and a copy never get the name of another one.</summary>
[TestClass]
[DoNotParallelize]
public class EventSetNameTests
{
    [TestMethod]
    public void ANewSetGetsANumberThatIsFree()
        => Run((viewModel, sets) =>
        {
            AddNewSet(viewModel);
            AddNewSet(viewModel);

            // One of two sets is left, so the count alone would give the second number again.
            sets.RemoveAt(0);
            AddNewSet(viewModel);

            CollectionAssert.AreEqual(new[] { "New volume event set 2", "New volume event set 3" }, sets.Select(static set => set.Name).ToArray());
        });

    [TestMethod]
    public void ACopyGetsTheNextNameThatIsFree()
        => Run((viewModel, sets) =>
        {
            sets.Add(new VolumeEventSet { Name = "Door" });
            viewModel.SelectedSet = sets[0];
            viewModel.CloneSetCommand.Execute(null);
            viewModel.SelectedSet = sets[0];
            viewModel.CloneSetCommand.Execute(null);

            CollectionAssert.AreEqual(new[] { "Door", "Door (copy)", "Door (copy 2)" }, sets.Select(static set => set.Name).ToArray());
        });

    private static void AddNewSet(EventSetEditorWindowViewModel viewModel)
    {
        // The scope has one text service for all view models, and it reads the texts of the one that asked for it last.
        _ = ServiceLocator.ResolveService<ILocalizationService>().WithKeysFor(viewModel);

        viewModel.NewSetCommand.Execute(null);
    }

    private static void Run(Action<EventSetEditorWindowViewModel, List<EventSet>> body)
        => StaUiThread.Run(() =>
        {
            using var scope = new DialogServiceScope();
            using var workspace = Workspace.Create();
            var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(false);

            try
            {
                body(viewModel, workspace.Level.Settings.VolumeEventSets);
            }
            finally
            {
                viewModel.OnWindowClosed();
            }
        });
}
