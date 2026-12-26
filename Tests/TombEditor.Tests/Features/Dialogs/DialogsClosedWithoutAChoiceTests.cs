using System.Numerics;
using System.Windows.Input;
using TombEditor.Documents;
using TombEditor.Features.Dialogs.ImportedGeometryEditor;
using TombEditor.Features.Dialogs.Moveable;
using TombEditor.Features.Dialogs.SoundSource;
using TombEditor.Features.Dialogs.Static;
using TombEditor.Objects;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.WPF.Dialogs;

namespace TombEditor.Tests.Features.Dialogs;

/// <summary>A window that is closed by its X leaves the object as Cancel does: what was only tried out is taken back.</summary>
[TestClass]
[DoNotParallelize]
public sealed class DialogsClosedWithoutAChoiceTests
{
    [TestMethod]
    [DataRow("moveable", false)]
    [DataRow("moveable", true)]
    [DataRow("static", false)]
    [DataRow("static", true)]
    [DataRow("imported geometry", false)]
    [DataRow("imported geometry", true)]
    public void AColorThatWasTriedOut_IsTakenBackAndDrawnAgain(string kind, bool isConfirmed)
    {
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var before = new Vector3(0.5f, 1.0f, 1.5f);
        var tried = new Vector3(2.0f, 0.0f, 0.0f);
        PositionBasedObjectInstance instance = kind switch
        {
            "moveable" => new MoveableInstance(),
            "static" => new StaticInstance(),
            _ => new ImportedGeometryInstance()
        };

        ((IColorable)instance).Color = before;
        _ = workspace.Room.AddObject(workspace.Level, instance);

        DialogViewModel viewModel = instance switch
        {
            MoveableInstance moveable => workspace.MakeWindow<MoveableWindowViewModel>(moveable),
            StaticInstance staticMesh => workspace.MakeWindow<StaticWindowViewModel>(staticMesh),
            _ => workspace.MakeWindow<ImportedGeometryWindowViewModel>((ImportedGeometryInstance)instance, workspace.Level.Settings)
        };

        workspace.Get<ObjectColors>().Apply((IColorable)instance, tried);

        if (viewModel is ImportedGeometryWindowViewModel geometry)
            geometry.Color = System.Windows.Media.Color.FromRgb(255, 0, 0);

        List<Vector3> drawn = [];
        workspace.Hear(change =>
        {
            if (change is ObjectChangedMessage { Object: IColorable colorable })
                drawn.Add(colorable.Color);
        });

        if (isConfirmed)
        {
            ICommand confirm = viewModel switch
            {
                MoveableWindowViewModel model => model.ConfirmCommand,
                StaticWindowViewModel model => model.ConfirmCommand,
                ImportedGeometryWindowViewModel model => model.OkCommand,
                _ => throw new InvalidOperationException()
            };

            confirm.Execute(null);
        }

        viewModel.OnClosed();

        Assert.AreEqual(isConfirmed ? tried : before, ((IColorable)instance).Color);

        if (!isConfirmed)
            CollectionAssert.AreEqual(new[] { before }, drawn, "The 3D view hears of the color that came back.");
    }

    [TestMethod]
    public void TheTestSoundOfASoundSource_StopsWhenTheWindowCloses()
    {
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create();
        int stops = 0;
        var viewModel = workspace.MakeWindow<SoundSourceWindowViewModel>(new SoundSourceInstance(), new Action(() => stops++));

        viewModel.OnClosed();

        Assert.AreEqual(1, stops);
    }
}
